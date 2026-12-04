using GTec.Application.Masters;
using GTec.Application.Masters.Dtos;
using Google.Apis.Admin.Directory.directory_v1;
using Google.Apis.Admin.Directory.directory_v1.Data;
using Google.Apis.Auth.OAuth2;
using Google.Apis.Http;
using Google.Apis.Services;
using Microsoft.Extensions.Configuration;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GTec.Infrastructure.Services.Masters
{
    /// <summary>
    /// 正式 Google Workspace 員工同步來源。
    ///
    /// Cloud Run 正式環境採用 Keyless 架構：
    /// 1. 使用 Application Default Credentials 取得目前 Cloud Run 執行服務帳戶身分。
    /// 2. 使用 IAM Credentials signJwt 由服務帳戶簽署 Domain-Wide Delegation JWT。
    /// 3. 透過 sub = GoogleWorkspace:AdminEmail 冒充管理員呼叫 Admin SDK Directory API。
    ///
    /// 必要設定：
    /// GoogleWorkspace:AdminEmail，例如 admin@gtecsi.com.tw
    /// GoogleWorkspace:CustomerId，通常可使用 my_customer
    /// GoogleWorkspace:Domain，例如 gtecsi.com.tw
    ///
    /// Keyless 設定：
    /// GoogleWorkspace:ServiceAccountKeyPath = 空字串
    /// GoogleWorkspace:ServiceAccountJson = 空字串
    /// GoogleWorkspace:ServiceAccountEmail 可選；若未設定，Cloud Run 會從 Metadata Server 取得 default service account email。
    ///
    /// Google Workspace Admin Console 需完成 Domain-wide Delegation 授權，scope：
    /// https://www.googleapis.com/auth/admin.directory.user.readonly
    ///
    /// 服務帳戶也需要可以呼叫 IAM Credentials signJwt。
    /// 若是簽署自身服務帳戶，仍建議確認該執行身分具備 roles/iam.serviceAccountTokenCreator 或等效權限。
    /// </summary>
    public class GoogleAdminSdkEmployeeSource : IGoogleWorkspaceEmployeeSource
    {
        private const string DirectoryUserReadonlyScope = "https://www.googleapis.com/auth/admin.directory.user.readonly";
        private const string CloudPlatformScope = "https://www.googleapis.com/auth/cloud-platform";

        private readonly IConfiguration _configuration;

        public GoogleAdminSdkEmployeeSource(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        public async Task<IReadOnlyList<GoogleWorkspaceEmployeeDto>> GetEmployeesAsync(CancellationToken cancellationToken = default)
        {
            var section = _configuration.GetSection("GoogleWorkspace");

            var adminEmail = NormalizeOptional(section["AdminEmail"]);
            var customerId = NormalizeOptional(section["CustomerId"]) ?? "my_customer";
            var domain = NormalizeOptional(section["Domain"]);
            var orgUnitPath = NormalizeOptional(section["OrgUnitPath"]);
            var includeSuspendedUsers = bool.TryParse(section["IncludeSuspendedUsers"], out var includeSuspended) && includeSuspended;

            if (string.IsNullOrWhiteSpace(adminEmail))
            {
                throw new InvalidOperationException("尚未設定 GoogleWorkspace:AdminEmail，無法同步 Google Workspace 員工資料。");
            }

            var credential = await CreateCredentialAsync(section, adminEmail, cancellationToken);
            var service = new DirectoryService(new BaseClientService.Initializer
            {
                HttpClientInitializer = credential,
                ApplicationName = "GTec Procurix"
            });

            var result = new List<GoogleWorkspaceEmployeeDto>();
            string? pageToken = null;

            do
            {
                var request = service.Users.List();
                request.Customer = customerId;
                request.MaxResults = 500;
                request.PageToken = pageToken;
                request.OrderBy = UsersResource.ListRequest.OrderByEnum.Email;
                request.Projection = UsersResource.ListRequest.ProjectionEnum.Full;
                request.ShowDeleted = "false";

                if (!string.IsNullOrWhiteSpace(domain))
                {
                    request.Domain = domain;
                }

                if (!string.IsNullOrWhiteSpace(orgUnitPath))
                {
                    request.Query = $"orgUnitPath='{orgUnitPath}'";
                }

                var response = await request.ExecuteAsync(cancellationToken);
                var users = response.UsersValue ?? new List<User>();

                foreach (var user in users)
                {
                    if (string.IsNullOrWhiteSpace(user.PrimaryEmail))
                    {
                        continue;
                    }

                    if (!includeSuspendedUsers && user.Suspended == true)
                    {
                        continue;
                    }

                    result.Add(new GoogleWorkspaceEmployeeDto
                    {
                        GwsUserId = user.Id,
                        DisplayName = ResolveDisplayName(user),
                        Email = user.PrimaryEmail.Trim().ToLowerInvariant(),
                        DepartmentId = ResolveDepartment(user),
                        JobTitle = ResolveJobTitle(user),
                        Mobile = ResolvePhone(user),
                        GwsOrgUnitPath = user.OrgUnitPath,
                        IsSuspended = user.Suspended == true
                    });
                }

                pageToken = response.NextPageToken;
            }
            while (!string.IsNullOrWhiteSpace(pageToken));

            return result;
        }

        private static async Task<IConfigurableHttpClientInitializer> CreateCredentialAsync(
            IConfigurationSection section,
            string adminEmail,
            CancellationToken cancellationToken)
        {
            var serviceAccountJson = NormalizeOptional(section["ServiceAccountJson"]);
            var serviceAccountKeyPath = NormalizeOptional(section["ServiceAccountKeyPath"]);

            if (!string.IsNullOrWhiteSpace(serviceAccountJson))
            {
                using var stream = new MemoryStream(Encoding.UTF8.GetBytes(serviceAccountJson));
                return GoogleCredential.FromStream(stream)
                    .CreateScoped(DirectoryUserReadonlyScope)
                    .CreateWithUser(adminEmail);
            }

            if (!string.IsNullOrWhiteSpace(serviceAccountKeyPath))
            {
                if (!File.Exists(serviceAccountKeyPath))
                {
                    throw new FileNotFoundException("找不到 Google Workspace Service Account JSON Key 檔案。", serviceAccountKeyPath);
                }

                return GoogleCredential.FromFile(serviceAccountKeyPath)
                    .CreateScoped(DirectoryUserReadonlyScope)
                    .CreateWithUser(adminEmail);
            }

            var serviceAccountEmail = NormalizeOptional(section["ServiceAccountEmail"])
                ?? await TryGetDefaultServiceAccountEmailFromMetadataAsync(cancellationToken);

            if (string.IsNullOrWhiteSpace(serviceAccountEmail))
            {
                throw new InvalidOperationException("目前採用 Keyless Google Workspace 同步，但無法取得服務帳戶 Email。請在 Cloud Run 執行，或設定 GoogleWorkspace:ServiceAccountEmail。");
            }

            var adc = await GoogleCredential.GetApplicationDefaultAsync(cancellationToken);
            adc = adc.CreateScoped(CloudPlatformScope);

            return new KeylessDomainWideDelegationCredential(
                adc,
                serviceAccountEmail,
                adminEmail,
                new[] { DirectoryUserReadonlyScope });
        }

        private static async Task<string?> TryGetDefaultServiceAccountEmailFromMetadataAsync(CancellationToken cancellationToken)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, "http://metadata.google.internal/computeMetadata/v1/instance/service-accounts/default/email");
            request.Headers.Add("Metadata-Flavor", "Google");

            try
            {
                using var response = await SharedHttpClient.Instance.SendAsync(request, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    return null;
                }

                var email = await response.Content.ReadAsStringAsync(cancellationToken);
                return NormalizeOptional(email);
            }
            catch
            {
                return null;
            }
        }

        private static string ResolveDisplayName(User user)
        {
            return NormalizeOptional(user.Name?.FullName)
                ?? NormalizeOptional(user.Name?.GivenName)
                ?? NormalizeOptional(user.PrimaryEmail)
                ?? string.Empty;
        }

        private static string? ResolveDepartment(User user)
        {
            var organization = GetPrimaryOrganization(user);
            return NormalizeOptional(organization?.Department);
        }

        private static string? ResolveJobTitle(User user)
        {
            var organization = GetPrimaryOrganization(user);
            return NormalizeOptional(organization?.Title);
        }

        private static string? ResolvePhone(User user)
        {
            var phones = user.Phones as IEnumerable<UserPhone>;
            if (phones == null)
            {
                return null;
            }

            var primaryPhone = phones.FirstOrDefault(x => x.Primary == true);
            var mobilePhone = phones.FirstOrDefault(x => string.Equals(x.Type, "mobile", StringComparison.OrdinalIgnoreCase));
            var workPhone = phones.FirstOrDefault(x => string.Equals(x.Type, "work", StringComparison.OrdinalIgnoreCase));

            return NormalizeOptional(primaryPhone?.Value)
                ?? NormalizeOptional(mobilePhone?.Value)
                ?? NormalizeOptional(workPhone?.Value)
                ?? NormalizeOptional(phones.FirstOrDefault()?.Value);
        }

        private static UserOrganization? GetPrimaryOrganization(User user)
        {
            var organizations = user.Organizations as IEnumerable<UserOrganization>;
            if (organizations == null)
            {
                return null;
            }

            return organizations.FirstOrDefault(x => x.Primary == true) ?? organizations.FirstOrDefault();
        }

        private static string? NormalizeOptional(string? value)
        {
            var normalized = value?.Trim();
            return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
        }

        private sealed class KeylessDomainWideDelegationCredential : IConfigurableHttpClientInitializer, IHttpExecuteInterceptor
        {
            private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
            {
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            };

            private readonly GoogleCredential _adcCredential;
            private readonly string _serviceAccountEmail;
            private readonly string _adminEmail;
            private readonly string[] _scopes;
            private readonly SemaphoreSlim _tokenLock = new(1, 1);

            private string? _accessToken;
            private DateTimeOffset _expiresAtUtc;

            public KeylessDomainWideDelegationCredential(
                GoogleCredential adcCredential,
                string serviceAccountEmail,
                string adminEmail,
                IReadOnlyCollection<string> scopes)
            {
                _adcCredential = adcCredential;
                _serviceAccountEmail = serviceAccountEmail;
                _adminEmail = adminEmail;
                _scopes = scopes.ToArray();
            }

            public void Initialize(ConfigurableHttpClient httpClient)
            {
                httpClient.MessageHandler.ExecuteInterceptors.Add(this);
            }

            public async Task InterceptAsync(HttpRequestMessage request, CancellationToken cancellationToken)
            {
                var token = await GetAccessTokenAsync(cancellationToken);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            }

            private async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken)
            {
                if (!string.IsNullOrWhiteSpace(_accessToken) && _expiresAtUtc > DateTimeOffset.UtcNow.AddMinutes(5))
                {
                    return _accessToken;
                }

                await _tokenLock.WaitAsync(cancellationToken);
                try
                {
                    if (!string.IsNullOrWhiteSpace(_accessToken) && _expiresAtUtc > DateTimeOffset.UtcNow.AddMinutes(5))
                    {
                        return _accessToken;
                    }

                    var assertion = await CreateSignedJwtAssertionAsync(cancellationToken);
                    var tokenResponse = await ExchangeAssertionForAccessTokenAsync(assertion, cancellationToken);

                    _accessToken = tokenResponse.AccessToken;
                    _expiresAtUtc = DateTimeOffset.UtcNow.AddSeconds(Math.Max(tokenResponse.ExpiresIn - 60, 60));

                    return _accessToken;
                }
                finally
                {
                    _tokenLock.Release();
                }
            }

            private async Task<string> CreateSignedJwtAssertionAsync(CancellationToken cancellationToken)
            {
                var now = DateTimeOffset.UtcNow;
                var payload = new
                {
                    iss = _serviceAccountEmail,
                    sub = _adminEmail,
                    scope = string.Join(' ', _scopes),
                    aud = "https://oauth2.googleapis.com/token",
                    iat = now.ToUnixTimeSeconds(),
                    exp = now.AddMinutes(55).ToUnixTimeSeconds()
                };

                var payloadJson = JsonSerializer.Serialize(payload, JsonOptions);
                if (_adcCredential.UnderlyingCredential is not ITokenAccess tokenAccess)
                {
                    throw new InvalidOperationException("Application Default Credentials 無法取得 OAuth access token，請確認 Cloud Run 執行身分或本機 ADC 設定。");
                }

                var adcAccessToken = await tokenAccess.GetAccessTokenForRequestAsync(cancellationToken: cancellationToken);
                var requestUri = $"https://iamcredentials.googleapis.com/v1/projects/-/serviceAccounts/{Uri.EscapeDataString(_serviceAccountEmail)}:signJwt";

                using var request = new HttpRequestMessage(HttpMethod.Post, requestUri);
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", adcAccessToken);
                request.Content = JsonContent.Create(new { payload = payloadJson }, options: JsonOptions);

                using var response = await SharedHttpClient.Instance.SendAsync(request, cancellationToken);
                var responseText = await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    throw new InvalidOperationException($"Google IAM Credentials signJwt 失敗：{(int)response.StatusCode} {response.ReasonPhrase}。{responseText}");
                }

                var signJwtResponse = JsonSerializer.Deserialize<SignJwtResponse>(responseText, JsonOptions);
                if (string.IsNullOrWhiteSpace(signJwtResponse?.SignedJwt))
                {
                    throw new InvalidOperationException("Google IAM Credentials signJwt 未回傳 signedJwt。");
                }

                return signJwtResponse.SignedJwt;
            }

            private static async Task<TokenResponse> ExchangeAssertionForAccessTokenAsync(string assertion, CancellationToken cancellationToken)
            {
                using var request = new HttpRequestMessage(HttpMethod.Post, "https://oauth2.googleapis.com/token");
                request.Content = new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                    ["assertion"] = assertion
                });

                using var response = await SharedHttpClient.Instance.SendAsync(request, cancellationToken);
                var responseText = await response.Content.ReadAsStringAsync(cancellationToken);

                if (!response.IsSuccessStatusCode)
                {
                    throw new InvalidOperationException($"Google OAuth JWT Bearer Token 交換失敗：{(int)response.StatusCode} {response.ReasonPhrase}。{responseText}");
                }

                var tokenResponse = JsonSerializer.Deserialize<TokenResponse>(responseText, JsonOptions);
                if (string.IsNullOrWhiteSpace(tokenResponse?.AccessToken))
                {
                    throw new InvalidOperationException("Google OAuth JWT Bearer Token 交換成功，但未回傳 access_token。");
                }

                return tokenResponse;
            }
        }

        private sealed class SignJwtResponse
        {
            [JsonPropertyName("signedJwt")]
            public string? SignedJwt { get; set; }
        }

        private sealed class TokenResponse
        {
            [JsonPropertyName("access_token")]
            public string? AccessToken { get; set; }

            [JsonPropertyName("expires_in")]
            public int ExpiresIn { get; set; }
        }

        private static class SharedHttpClient
        {
            public static readonly HttpClient Instance = new()
            {
                Timeout = TimeSpan.FromSeconds(100)
            };
        }
    }
}
