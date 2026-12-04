using System.Globalization;
using System.Text;
using System.Text.Json;
using GTec.Application.AgentTools;
using Microsoft.Extensions.Configuration;

namespace GTec.Infrastructure.Services.AgentTools;

public sealed class CompanyRegistryLookupService(IHttpClientFactory httpClientFactory, IConfiguration configuration) : ICompanyRegistryLookupService
{
    private const string OfficialProviderName = "經濟部商業發展署商工行政資料開放平臺";
    private const string OfficialDetailEndpoint = "https://data.gcis.nat.gov.tw/od/data/api/5F64D864-61CB-4D0D-8AD9-492047CC1EA6";
    private const string OfficialKeywordEndpoint = "https://data.gcis.nat.gov.tw/od/data/api/6BBA2268-1367-4B42-9CCA-BC17499EBE8C";

    public async Task<CompanyRegistryLookupResult> LookupAsync(
        string? businessNo,
        string? companyName,
        CancellationToken cancellationToken = default)
    {
        var section = configuration.GetSection("CompanyRegistry");
        var configuredEndpoint = section["Endpoint"];

        // 保留自訂 Provider 能力；未設定 Endpoint 時直接使用經濟部官方 GCIS API。
        if (!string.IsNullOrWhiteSpace(configuredEndpoint))
            return await LookupConfiguredProviderAsync(configuredEndpoint, section, businessNo, companyName, cancellationToken);

        return await LookupOfficialGcisAsync(businessNo, companyName, cancellationToken);
    }

    private async Task<CompanyRegistryLookupResult> LookupOfficialGcisAsync(
        string? businessNo,
        string? companyName,
        CancellationToken cancellationToken)
    {
        var normalizedBusinessNo = NormalizeBusinessNo(businessNo);
        if (!string.IsNullOrWhiteSpace(normalizedBusinessNo))
            return await LookupOfficialDetailAsync(normalizedBusinessNo, cancellationToken);

        var acceptedNames = BuildAcceptedCompanyNames(companyName);
        if (acceptedNames.Count == 0)
            return Error(OfficialProviderName, "候選供應商缺少統一編號與公司名稱，無法查詢公司登記資料。", "");

        // Candidate 探索結果可能同時具有法定名稱、簡稱及 Agent 原始名稱。
        // 例如「士林電機廠股份有限公司」的常用簡稱為「士林電機」；
        // 官方關鍵字 API 對完整名稱可能無結果，因此必須依序用所有已知名稱查詢，
        // 但最終命中仍以 deterministic exact/canonical 規則確認，避免誤綁其他公司。
        string? lastRaw = null;
        string? lastSafeUrl = null;
        foreach (var queryName in acceptedNames.SelectMany(BuildCompanyNameLookupTerms).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var keywordFilter = $"Company_Name like {queryName} and Company_Status eq 01";
            var keywordUrl = BuildOfficialUrl(OfficialKeywordEndpoint, keywordFilter, 50);
            var keywordResponse = await SendAsync(keywordUrl, OfficialProviderName, cancellationToken);
            if (keywordResponse.Error != null)
                return keywordResponse.Error;

            var keywordRaw = keywordResponse.Raw!;
            lastRaw = keywordRaw;
            lastSafeUrl = keywordResponse.SafeUrl;
            try
            {
                using var document = JsonDocument.Parse(keywordRaw);
                var keywordItem = SelectCompanyByName(document.RootElement, acceptedNames);
                if (!keywordItem.HasValue)
                    continue;

                var foundBusinessNo = Text(keywordItem.Value, "BusinessNo", "Business_Accounting_NO", "統一編號", "ban");
                if (string.IsNullOrWhiteSpace(foundBusinessNo))
                    return ParseOfficialResult(keywordItem.Value, keywordRaw, keywordResponse.SafeUrl);

                return await LookupOfficialDetailAsync(foundBusinessNo, cancellationToken);
            }
            catch (Exception ex)
            {
                return Error(OfficialProviderName, $"經濟部公司名稱查詢回應解析失敗：{ex.Message}", keywordRaw, keywordResponse.SafeUrl);
            }
        }

        return new()
        {
            ProviderStatus = "NotFound",
            SourceName = OfficialProviderName,
            SourceUrl = lastSafeUrl,
            RawResponse = lastRaw ?? string.Empty
        };
    }

    private async Task<CompanyRegistryLookupResult> LookupOfficialDetailAsync(string businessNo, CancellationToken cancellationToken)
    {
        var detailFilter = $"Business_Accounting_NO eq {NormalizeBusinessNo(businessNo)}";
        var detailUrl = BuildOfficialUrl(OfficialDetailEndpoint, detailFilter, 10);
        var detailResponse = await SendAsync(detailUrl, OfficialProviderName, cancellationToken);
        if (detailResponse.Error != null)
            return detailResponse.Error;

        var raw = detailResponse.Raw!;
        try
        {
            using var document = JsonDocument.Parse(raw);
            var item = SelectItem(document.RootElement);
            if (!item.HasValue)
                return new()
                {
                    ProviderStatus = "NotFound",
                    SourceName = OfficialProviderName,
                    SourceUrl = detailResponse.SafeUrl,
                    RawResponse = raw
                };

            return ParseOfficialResult(item.Value, raw, detailResponse.SafeUrl);
        }
        catch (Exception ex)
        {
            return Error(OfficialProviderName, $"經濟部公司登記回應解析失敗：{ex.Message}", raw, detailResponse.SafeUrl);
        }
    }

    private async Task<CompanyRegistryLookupResult> LookupConfiguredProviderAsync(
        string endpoint,
        IConfigurationSection section,
        string? businessNo,
        string? companyName,
        CancellationToken cancellationToken)
    {
        var sourceName = section["ProviderName"] ?? "公司登記公開資料";
        var url = endpoint.Replace("{businessNo}", Uri.EscapeDataString(businessNo?.Trim() ?? string.Empty), StringComparison.OrdinalIgnoreCase)
            .Replace("{companyName}", Uri.EscapeDataString(companyName?.Trim() ?? string.Empty), StringComparison.OrdinalIgnoreCase);

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        var apiKey = section["ApiKey"];
        var apiKeyHeader = section["ApiKeyHeader"];
        if (!string.IsNullOrWhiteSpace(apiKey) && !string.IsNullOrWhiteSpace(apiKeyHeader))
            request.Headers.TryAddWithoutValidation(apiKeyHeader, apiKey);

        string raw;
        HttpResponseMessage response;
        try
        {
            response = await httpClientFactory.CreateClient().SendAsync(request, cancellationToken);
            raw = await response.Content.ReadAsStringAsync(cancellationToken);
            if (!string.IsNullOrWhiteSpace(apiKey)) raw = raw.Replace(apiKey, "***", StringComparison.Ordinal);
        }
        catch (Exception ex)
        {
            return Error(sourceName, ex.Message, "");
        }

        var safeUrl = SanitizeUrl(url);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound || string.IsNullOrWhiteSpace(raw))
            return new() { ProviderStatus = "NotFound", SourceName = sourceName, SourceUrl = safeUrl, RawResponse = raw };
        if (!response.IsSuccessStatusCode)
            return Error(sourceName, $"Registry provider returned HTTP {(int)response.StatusCode}.", raw, safeUrl);

        try
        {
            using var document = JsonDocument.Parse(raw);
            var item = SelectItem(document.RootElement);
            if (!item.HasValue) return new() { ProviderStatus = "NotFound", SourceName = sourceName, SourceUrl = safeUrl, RawResponse = raw };
            return ParseResult(item.Value, sourceName, raw, safeUrl);
        }
        catch (Exception ex)
        {
            return Error(sourceName, $"Registry response parsing failed: {ex.Message}", raw, safeUrl);
        }
    }

    private async Task<(string? Raw, string? SafeUrl, CompanyRegistryLookupResult? Error)> SendAsync(string url, string sourceName, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            using var response = await httpClientFactory.CreateClient().SendAsync(request, cancellationToken);
            var raw = await response.Content.ReadAsStringAsync(cancellationToken);
            var safeUrl = SanitizeUrl(url);

            if (response.StatusCode == System.Net.HttpStatusCode.NotFound || string.IsNullOrWhiteSpace(raw))
                return (raw, safeUrl, new CompanyRegistryLookupResult { ProviderStatus = "NotFound", SourceName = sourceName, SourceUrl = safeUrl, RawResponse = raw });

            if (!response.IsSuccessStatusCode)
                return (raw, safeUrl, Error(sourceName, BuildOfficialHttpError(response.StatusCode, raw), raw, safeUrl));

            // GCIS 某些介接限制會以 HTTP 200 回傳文字訊息，因此仍需檢查內容。
            if (raw.Contains("非授權介接之IP", StringComparison.OrdinalIgnoreCase))
                return (raw, safeUrl, Error(sourceName, "經濟部商工 API 拒絕目前來源 IP。此 API 採來源 IP 白名單，請先向商工行政資料開放平臺登記實際對外 IP；Cloud Run 正式環境需使用固定 Egress IP。", raw, safeUrl));
            if (raw.Contains("介接服務達上限", StringComparison.OrdinalIgnoreCase) || raw.Contains("超出", StringComparison.OrdinalIgnoreCase))
                return (raw, safeUrl, Error(sourceName, "經濟部商工 API 目前達到介接使用量或連線限制，請稍後再試。", raw, safeUrl));
            if (raw.Contains("此API不存在", StringComparison.OrdinalIgnoreCase) || raw.Contains("此API不開放", StringComparison.OrdinalIgnoreCase))
                return (raw, safeUrl, Error(sourceName, "經濟部商工 API 目前不可用或端點已停用。", raw, safeUrl));

            return (raw, safeUrl, null);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return (null, SanitizeUrl(url), Error(sourceName, "經濟部商工 API 查詢逾時。", "", SanitizeUrl(url)));
        }
        catch (Exception ex)
        {
            return (null, SanitizeUrl(url), Error(sourceName, $"經濟部商工 API 連線失敗：{ex.Message}", "", SanitizeUrl(url)));
        }
    }

    private static string BuildOfficialHttpError(System.Net.HttpStatusCode statusCode, string raw)
    {
        if (raw.Contains("非授權介接之IP", StringComparison.OrdinalIgnoreCase))
            return "經濟部商工 API 拒絕目前來源 IP。此 API 採來源 IP 白名單，請先登記實際對外 IP。";
        return $"經濟部商工 API 回傳 HTTP {(int)statusCode}。";
    }

    private static string BuildOfficialUrl(string endpoint, string filter, int top)
        => $"{endpoint}?$format=json&$filter={Uri.EscapeDataString(filter)}&$skip=0&$top={top}";

    private static string? NormalizeBusinessNo(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var digits = new string(value.Where(char.IsDigit).ToArray());
        return digits.Length == 8 ? digits : null;
    }

    private static CompanyRegistryLookupResult ParseOfficialResult(JsonElement item, string raw, string? sourceUrl)
        => ParseResult(item, OfficialProviderName, raw, sourceUrl);

    private static CompanyRegistryLookupResult ParseResult(JsonElement value, string sourceName, string raw, string? sourceUrl)
        => new()
        {
            ProviderStatus = "Found",
            SourceName = sourceName,
            SourceUrl = sourceUrl,
            RawResponse = raw,
            BusinessNo = Text(value, "BusinessNo", "Business_Accounting_NO", "統一編號", "ban"),
            RegisteredName = Text(value, "RegisteredName", "Company_Name", "公司名稱", "name"),
            CompanyStatus = Text(value, "CompanyStatus", "Company_Status_Desc", "公司狀況", "status"),
            CompanyType = Text(value, "CompanyType", "Company_Type_Desc", "組織別名稱", "type"),
            ResponsiblePerson = Text(value, "ResponsiblePerson", "Responsible_Name", "代表人姓名", "負責人姓名"),
            RegisteredAddress = Text(value, "RegisteredAddress", "Company_Location", "公司所在地", "address"),
            CapitalAmount = Decimal(value, "CapitalAmount", "Capital_Stock_Amount", "資本總額"),
            PaidInCapitalAmount = Decimal(value, "PaidInCapitalAmount", "Paid_In_Capital_Amount", "實收資本額"),
            EstablishmentDate = Date(value, "EstablishmentDate", "Company_Setup_Date", "設立日期"),
            LastApprovedDate = Date(value, "LastApprovedDate", "Change_Of_Approval_Data", "最後核准變更日期")
        };

    private static JsonElement? SelectCompanyByName(JsonElement root, IReadOnlyCollection<string> acceptedNames)
    {
        var items = EnumerateItems(root).ToArray();
        if (items.Length == 0 || acceptedNames.Count == 0) return null;

        var normalizedTargets = acceptedNames.Select(NormalizeName).ToHashSet(StringComparer.Ordinal);
        var canonicalTargets = acceptedNames.Select(CanonicalCompanyName).ToHashSet(StringComparer.Ordinal);

        // 第一順位：任一已知名稱完全一致（僅忽略 Unicode / 空白 / 標點 / 台臺差異）。
        foreach (var item in items)
        {
            var name = Text(item, "RegisteredName", "Company_Name", "公司名稱", "name");
            if (!string.IsNullOrWhiteSpace(name) && normalizedTargets.Contains(NormalizeName(name)))
                return item;
        }

        // 第二順位：任一已知名稱的標準化公司 key 完全一致。
        foreach (var item in items)
        {
            var name = Text(item, "RegisteredName", "Company_Name", "公司名稱", "name");
            if (!string.IsNullOrWhiteSpace(name) && canonicalTargets.Contains(CanonicalCompanyName(name)))
                return item;
        }

        // 不退回第一筆，避免名稱未命中時誤綁其他公司。
        return null;
    }

    private static IEnumerable<JsonElement> EnumerateItems(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in root.EnumerateArray()) yield return item;
            yield break;
        }

        if (root.ValueKind != JsonValueKind.Object) yield break;
        foreach (var name in new[] { "data", "result", "results", "items" })
        {
            if (!TryProperty(root, name, out var child)) continue;
            if (child.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in child.EnumerateArray()) yield return item;
                yield break;
            }
            if (child.ValueKind == JsonValueKind.Object)
            {
                yield return child;
                yield break;
            }
        }

        yield return root;
    }

    private static JsonElement? SelectItem(JsonElement root)
    {
        foreach (var item in EnumerateItems(root)) return item;
        return null;
    }

    private static readonly string[] LegalEntitySuffixes =
    [
        "股份有限公司",
        "有限公司",
        "無限公司",
        "兩合公司",
        "有限合夥",
        "商號",
        "企業社"
    ];

    private static string? NormalizeCompanyNameInput(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        return value.Normalize(NormalizationForm.FormKC).Trim();
    }


    private static IReadOnlyList<string> BuildAcceptedCompanyNames(string? companyName)
    {
        var result = new List<string>();
        var normalized = NormalizeCompanyNameInput(companyName);
        if (!string.IsNullOrWhiteSpace(normalized)) result.Add(normalized);
        return result;
    }

    private static IEnumerable<string> BuildCompanyNameLookupTerms(string companyName)
    {
        var terms = new List<string>();

        static void Add(List<string> target, string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return;
            var trimmed = value.Trim();
            if (trimmed.Length < 2 || target.Contains(trimmed, StringComparer.OrdinalIgnoreCase)) return;
            target.Add(trimmed);
        }

        Add(terms, companyName);

        var compact = CompactCompanyName(companyName);
        Add(terms, compact);

        var withoutLegalSuffix = RemoveLegalEntitySuffix(compact);
        Add(terms, withoutLegalSuffix);

        // 常見登記名稱會在品牌名後帶「廠」，例如「士林電機廠股份有限公司」。
        // GCIS 關鍵字查詢若完整名稱未命中，再以「士林電機」等常用核心名稱 fallback。
        if (withoutLegalSuffix.EndsWith("廠", StringComparison.Ordinal) && withoutLegalSuffix.Length > 1)
            Add(terms, withoutLegalSuffix[..^1]);

        var canonical = CanonicalCompanyName(companyName);
        Add(terms, canonical);

        return terms;
    }

    private static string NormalizeName(string value)
        => CompactCompanyName(value).ToUpperInvariant();

    private static string CanonicalCompanyName(string value)
    {
        var normalized = RemoveLegalEntitySuffix(CompactCompanyName(value));

        // 「台灣／臺灣」屬常見地域前綴，不是公司識別核心。
        // 僅在名稱開頭移除，避免改動公司名稱中段的合法文字。
        if (normalized.StartsWith("臺灣", StringComparison.Ordinal) && normalized.Length > 2)
            normalized = normalized[2..];

        return normalized.ToUpperInvariant();
    }

    private static string CompactCompanyName(string value)
    {
        var normalized = value.Normalize(NormalizationForm.FormKC).Trim();
        normalized = normalized.Replace("台灣", "臺灣", StringComparison.Ordinal);
        return new string(normalized.Where(char.IsLetterOrDigit).ToArray());
    }

    private static string RemoveLegalEntitySuffix(string value)
    {
        foreach (var suffix in LegalEntitySuffixes)
        {
            if (value.EndsWith(suffix, StringComparison.Ordinal) && value.Length > suffix.Length)
                return value[..^suffix.Length];
        }

        return value;
    }

    private static string? Text(JsonElement item, params string[] names)
    {
        foreach (var name in names)
            if (TryProperty(item, name, out var value) && value.ValueKind is not JsonValueKind.Null and not JsonValueKind.Undefined)
                return value.ValueKind == JsonValueKind.String ? value.GetString() : value.ToString();
        return null;
    }

    private static decimal? Decimal(JsonElement item, params string[] names)
        => decimal.TryParse(Text(item, names)?.Replace(",", ""), NumberStyles.Any, CultureInfo.InvariantCulture, out var value) ? value : null;

    private static DateTime? Date(JsonElement item, params string[] names)
    {
        var text = Text(item, names);
        if (DateTime.TryParse(text, out var date)) return date.Date;
        if (text?.Length == 7 && int.TryParse(text[..3], out var year) && int.TryParse(text.Substring(3, 2), out var month) && int.TryParse(text.Substring(5, 2), out var day))
            return new DateTime(year + 1911, month, day);
        return null;
    }

    private static bool TryProperty(JsonElement element, string name, out JsonElement value)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (!string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)) continue;
            value = property.Value;
            return true;
        }
        value = default;
        return false;
    }

    private static CompanyRegistryLookupResult Error(string sourceName, string message, string raw, string? url = null)
        => new() { ProviderStatus = "Error", SourceName = sourceName, SourceUrl = url, ErrorMessage = message, RawResponse = raw };

    private static string SanitizeUrl(string url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return url;
        var blocked = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "key", "api_key", "apikey", "token", "access_token", "secret", "authorization" };
        var pairs = uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Split('=', 2))
            .Where(x => !blocked.Contains(Uri.UnescapeDataString(x[0])))
            .Select(x => string.Join("=", x));
        var builder = new UriBuilder(uri) { Query = string.Join("&", pairs) };
        return builder.Uri.ToString();
    }
}
