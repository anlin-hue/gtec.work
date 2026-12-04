using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using GTec.Domain.Identity; // 修正 1: 確保 using 我們自訂的 User 類別

namespace GTec.Procurix.Web.Areas.Identity.Pages.Account
{
    [AllowAnonymous]
    public class RegisterModel : PageModel
    {
        // 修正 2: 確保所有泛型都使用 <User>
        private readonly SignInManager<User> _signInManager;
        private readonly UserManager<User> _userManager;
        private readonly IUserStore<User> _userStore;
        private readonly IUserEmailStore<User> _emailStore;
        private readonly ILogger<RegisterModel> _logger;
        private readonly IEmailSender _sender;

        public RegisterModel(
            UserManager<User> userManager,
            IUserStore<User> userStore,
            SignInManager<User> signInManager,
            ILogger<RegisterModel> logger,
            IEmailSender sender)
        {
            _userManager = userManager;
            _userStore = userStore;
            _emailStore = GetEmailStore();
            _signInManager = signInManager;
            _logger = logger;
            _sender = sender;
        }

        // --- 修正 3: 解決 CS8618 錯誤 (初始化屬性) ---
        [BindProperty]
        public InputModel Input { get; set; } = new(); // 提供預設值

        public string ReturnUrl { get; set; } = string.Empty; // 提供預設值

        public IList<AuthenticationScheme> ExternalLogins { get; set; } = new List<AuthenticationScheme>(); // 提供預設值
        // --- 修正結束 ---

        public class InputModel
        {
            [Required(ErrorMessage = "電子郵件是必填欄位。")]
            [EmailAddress(ErrorMessage = "請輸入有效的電子郵件地址。")]
            [Display(Name = "Email")]
            public string Email { get; set; } = string.Empty; // 提供預設值

            [Required(ErrorMessage = "密碼是必填欄位。")]
            [StringLength(100, ErrorMessage = "{0} 必須至少 {2} 個字元長。", MinimumLength = 8)]
            [DataType(DataType.Password)]
            [Display(Name = "Password")]
            public string Password { get; set; } = string.Empty; // 提供預設值

            [DataType(DataType.Password)]
            [Display(Name = "Confirm password")]
            [Compare("Password", ErrorMessage = "密碼和確認密碼不相符。")]
            public string ConfirmPassword { get; set; } = string.Empty; // 提供預設值
        }


        public async Task OnGetAsync(string? returnUrl = null) // 修正 4: 接受 null
        {
            ReturnUrl = returnUrl ?? Url.Content("~/");
            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();
        }

        public async Task<IActionResult> OnPostAsync(string? returnUrl = null) // 修正 5: 接受 null
        {
            returnUrl ??= Url.Content("~/");
            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

            if (ModelState.IsValid)
            {
                var user = CreateUser(); // 這裡會建立 <User> 實例

                await _userStore.SetUserNameAsync(user, Input.Email, CancellationToken.None);
                await _emailStore.SetEmailAsync(user, Input.Email, CancellationToken.None);
                var result = await _userManager.CreateAsync(user, Input.Password);

                if (result.Succeeded)
                {
                    _logger.LogInformation("使用者已建立一組帶有密碼的新帳號。");

                    var userId = await _userManager.GetUserIdAsync(user);
                    var code = await _userManager.GenerateEmailConfirmationTokenAsync(user);
                    code = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(code));
                    var callbackUrl = Url.Page(
                        "/Account/ConfirmEmail",
                        pageHandler: null,
                        values: new { area = "Identity", userId = userId, code = code, returnUrl = returnUrl },
                        protocol: Request.Scheme);

                    // 確保 callbackUrl 不是 null
                    if (callbackUrl != null)
                    {
                        // 觸發我們在步驟二建立的 EmailSender
                        await _sender.SendEmailAsync(Input.Email, "G-Tec 系統：確認您的帳號",
                            $"請點選 <a href='{HtmlEncoder.Default.Encode(callbackUrl)}'>這裡</a> 來確認您的 G-Tec 系統帳號。");
                    }

                    if (_userManager.Options.SignIn.RequireConfirmedAccount)
                    {
                        return RedirectToPage("RegisterConfirmation", new { email = Input.Email, returnUrl = returnUrl });
                    }
                    else
                    {
                        await _signInManager.SignInAsync(user, isPersistent: false);
                        return LocalRedirect(returnUrl);
                    }
                }
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
            }

            // 如果執行到這裡，表示有地方失敗，重新顯示表單
            return Page();
        }

        private User CreateUser()
        {
            try
            {
                return Activator.CreateInstance<User>();
            }
            catch
            {
                throw new InvalidOperationException($"無法建立 '{nameof(User)}' 的實例。 " +
                    $"請確保 '{nameof(User)}' 不是抽象類別且具有無參數建構函式。");
            }
        }

        private IUserEmailStore<User> GetEmailStore()
        {
            if (!_userManager.SupportsUserEmail)
            {
                throw new NotSupportedException("目前的 UI 需要一個支援電子郵件的使用者儲存庫。");
            }
            return (IUserEmailStore<User>)_userStore;
        }
    }
}