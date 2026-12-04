using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace GTec.Procurix.Web.Controllers
{
    [Authorize]
    public class AccountController : Controller
    {
        // GET: /Account/
        public IActionResult Index()
        {
            ViewBag.HeaderType = "User"; // or User/Default/Page
            return View();
        }

        // GET: /Account/IdentityPages
        [HttpGet]
        [Authorize(Roles = "SYSTEM_ADMINISTRATOR")]
        public IActionResult IdentityPages(string? key = null)
        {
            ViewBag.HeaderType = "User"; // 與 Index 相同的 HeaderType

            var model = new IdentityPagesViewModel
            {
                PageKey = key,
                IsAuthenticated = User?.Identity?.IsAuthenticated == true,
                AuthenticationType = User?.Identity?.AuthenticationType,
                Name = User?.Identity?.Name,
                KnownGoogleWorkspaceAttributes = GetKnownGoogleWorkspaceAttributes(),
                CurrentClaims = GetCurrentClaims()
            };

            return View(model);
        }

        private IReadOnlyList<CurrentClaimItem> GetCurrentClaims()
        {
            if (User?.Identity?.IsAuthenticated != true)
            {
                return Array.Empty<CurrentClaimItem>();
            }

            return User.Claims
                .OrderBy(claim => claim.Type, StringComparer.OrdinalIgnoreCase)
                .Select(claim => new CurrentClaimItem
                {
                    Type = claim.Type,
                    Value = claim.Value,
                    ValueType = claim.ValueType,
                    Issuer = claim.Issuer
                })
                .ToList();
        }

        private static IReadOnlyList<GoogleWorkspaceAttributeItem> GetKnownGoogleWorkspaceAttributes()
        {
            return new List<GoogleWorkspaceAttributeItem>
            {
                new()
                {
                    Name = "使用者唯一識別碼",
                    ClaimType = ClaimTypes.NameIdentifier,
                    GoogleField = "sub",
                    Description = "Google 帳號的唯一 ID，適合用來對應系統使用者，不建議用 Email 當唯一鍵。",
                    Availability = "基本登入即可取得"
                },
                new()
                {
                    Name = "電子郵件",
                    ClaimType = ClaimTypes.Email,
                    GoogleField = "email",
                    Description = "使用者 Google Workspace / Google 帳號 Email。",
                    Availability = "基本登入即可取得"
                },
                new()
                {
                    Name = "Email 是否驗證",
                    ClaimType = "email_verified",
                    GoogleField = "email_verified",
                    Description = "Google 回傳此 Email 是否已驗證。",
                    Availability = "基本登入通常可取得，實際依回傳 Claim 為準"
                },
                new()
                {
                    Name = "顯示名稱",
                    ClaimType = ClaimTypes.Name,
                    GoogleField = "name",
                    Description = "Google 帳號顯示名稱。",
                    Availability = "profile scope 可取得"
                },
                new()
                {
                    Name = "名字",
                    ClaimType = ClaimTypes.GivenName,
                    GoogleField = "given_name",
                    Description = "Google 個人資料中的 Given Name。",
                    Availability = "profile scope 可取得"
                },
                new()
                {
                    Name = "姓氏",
                    ClaimType = ClaimTypes.Surname,
                    GoogleField = "family_name",
                    Description = "Google 個人資料中的 Family Name。",
                    Availability = "profile scope 可取得"
                },
                new()
                {
                    Name = "個人照片",
                    ClaimType = "picture",
                    GoogleField = "picture",
                    Description = "Google 個人圖片 URL；需在 GoogleOptions 設定 ClaimActions.MapJsonKey(\"picture\", \"picture\")。",
                    Availability = "profile scope 可取得"
                },
                new()
                {
                    Name = "語系",
                    ClaimType = "locale",
                    GoogleField = "locale",
                    Description = "使用者 Google 帳號偏好語系。",
                    Availability = "Google 有回傳時可取得"
                },
                new()
                {
                    Name = "Google Workspace 網域",
                    ClaimType = "hd",
                    GoogleField = "hd",
                    Description = "Hosted Domain，例如 gtecsi.com.tw；適合做企業網域判斷，但仍應搭配後端權限控管。",
                    Availability = "Workspace 帳號且 OAuth 回傳 hd 時可取得"
                }
            };
        }
    }

    public sealed class IdentityPagesViewModel
    {
        public string? PageKey { get; set; }
        public bool IsAuthenticated { get; set; }
        public string? AuthenticationType { get; set; }
        public string? Name { get; set; }
        public IReadOnlyList<GoogleWorkspaceAttributeItem> KnownGoogleWorkspaceAttributes { get; set; } = Array.Empty<GoogleWorkspaceAttributeItem>();
        public IReadOnlyList<CurrentClaimItem> CurrentClaims { get; set; } = Array.Empty<CurrentClaimItem>();
    }

    public sealed class GoogleWorkspaceAttributeItem
    {
        public string Name { get; set; } = string.Empty;
        public string ClaimType { get; set; } = string.Empty;
        public string GoogleField { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Availability { get; set; } = string.Empty;
    }

    public sealed class CurrentClaimItem
    {
        public string Type { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
        public string ValueType { get; set; } = string.Empty;
        public string Issuer { get; set; } = string.Empty;
    }
}
