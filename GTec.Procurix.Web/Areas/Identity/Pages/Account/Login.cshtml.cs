// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Google;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Logging;
using GTec.Domain.Identity; // 保持這個 using
using GTec.Domain.Entities;
using GTec.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GTec.Procurix.Web.Areas.Identity.Pages.Account
{
    public class LoginModel : PageModel
    {
        // *** 修正 1: 將 IdentityUser 改為 User ***
        private readonly SignInManager<User> _signInManager;
        private readonly UserManager<User> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ApplicationDbContext _db;
        private readonly ILogger<LoginModel> _logger;

        // *** 修正 2: 將 IdentityUser 改為 User ***
        public LoginModel(
            SignInManager<User> signInManager,
            UserManager<User> userManager,
            RoleManager<IdentityRole> roleManager,
            ApplicationDbContext db,
            ILogger<LoginModel> logger)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _roleManager = roleManager;
            _db = db;
            _logger = logger;
        }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        [BindProperty]
        public InputModel Input { get; set; }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        public IList<AuthenticationScheme> ExternalLogins { get; set; }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        public string ReturnUrl { get; set; }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        [TempData]
        public string ErrorMessage { get; set; }

        private void AddPasswordFieldError(string message)
        {
            ModelState.AddModelError("Input.Password", message);
        }

        /// <summary>
        ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
        ///     directly from your code. This API may change or be removed in future releases.
        /// </summary>
        public class InputModel
        {
            /// <summary>
            ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
            ///     directly from your code. This API may change or be removed in future releases.
            /// </summary>
            [Required]
            [EmailAddress]
            public string Email { get; set; }

            /// <summary>
            ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
            ///     directly from your code. This API may change or be removed in future releases.
            /// </summary>
            [Required]
            [DataType(DataType.Password)]
            public string Password { get; set; }

            /// <summary>
            ///     This API supports the ASP.NET Core Identity default UI infrastructure and is not intended to be used
            ///     directly from your code. This API may change or be removed in future releases.
            /// </summary>
            [Display(Name = "Remember me?")]
            public bool RememberMe { get; set; }
        }

        public async Task<IActionResult> OnGetAsync(string returnUrl = null, bool localLogin = false, string oauthError = null)
        {
            returnUrl ??= Url.Content("~/");

            // 如果已經登入，直接回到原本要去的頁面。
            if (User?.Identity?.IsAuthenticated == true)
            {
                return LocalRedirect(returnUrl);
            }

            // 清除外部登入暫存 Cookie，避免前一次失敗的 Google OAuth 狀態影響下一次登入。
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();
            ReturnUrl = returnUrl;

            if (!string.IsNullOrEmpty(ErrorMessage))
            {
                ModelState.AddModelError(string.Empty, ErrorMessage);
            }

            if (!string.IsNullOrEmpty(oauthError))
            {
                ModelState.AddModelError(string.Empty, oauthError);
            }

            // 不再於 OnGet 直接 Challenge Google。
            // iOS / iPadOS 對伺服器端自動 302 到 Google 的流程容易發生 Correlation failed。
            // 統一先顯示登入頁，員工由 Google Workspace 按鈕登入；本機登入保留給未來外部人員。
            if (!ExternalLogins.Any(x =>
                string.Equals(x.Name, GoogleDefaults.AuthenticationScheme, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(x.DisplayName, "Google", StringComparison.OrdinalIgnoreCase)))
            {
                ModelState.AddModelError(string.Empty, "Google Workspace 登入尚未設定完成，請檢查 Google Authentication 設定。");
            }

            return Page();
        }

        public async Task<IActionResult> OnPostAsync(string returnUrl = null)
        {
            returnUrl ??= Url.Content("~/");

            ExternalLogins = (await _signInManager.GetExternalAuthenticationSchemesAsync()).ToList();

            if (ModelState.IsValid)
            {
                // This doesn't count login failures towards account lockout
                // To enable password failures to trigger account lockout, set lockoutOnFailure: true

                // *** 修正 3: 這裡的 Input.Email 是電子郵件，我們需要用它來登入 ***
                // 如果您的使用者名稱不是 Email，您需要先找出 User
                // var user = await _userManager.FindByEmailAsync(Input.Email);
                // var result = await _signInManager.PasswordSignInAsync(user, Input.Password, Input.RememberMe, lockoutOnFailure: false);

                // 預設情況下，Identity 鷹架使用 Email 作為 UserName
                var result = await _signInManager.PasswordSignInAsync(Input.Email, Input.Password, Input.RememberMe, lockoutOnFailure: false);

                if (result.Succeeded)
                {
                    var user = await _userManager.FindByEmailAsync(Input.Email);
                    if (user == null)
                    {
                        await _signInManager.SignOutAsync();
                        AddPasswordFieldError("找不到登入使用者資料。");
                        return Page();
                    }

                    var profile = await EnsureUserProfileAsync(user);
                    if (!profile.IsActive)
                    {
                        await _signInManager.SignOutAsync();
                        _logger.LogWarning("Blocked inactive local login. Email: {Email}. UserId: {UserId}", user.Email, user.Id);
                        AddPasswordFieldError("此系統帳號目前已停用，請洽系統管理員。");
                        return Page();
                    }

                    await EnsureDefaultUserRoleIfNoRoleAsync(user);
                    _logger.LogInformation("User logged in. UserId: {UserId}", user.Id);
                    return LocalRedirect(returnUrl);
                }
                if (result.RequiresTwoFactor)
                {
                    return RedirectToPage("./LoginWith2fa", new { ReturnUrl = returnUrl, RememberMe = Input.RememberMe });
                }
                if (result.IsLockedOut)
                {
                    _logger.LogWarning("User account locked out.");
                    return RedirectToPage("./Lockout");
                }
                else
                {
                    AddPasswordFieldError("帳號或密碼不正確，請重新確認後再試。");
                    return Page();
                }
            }

            // If we got this far, something failed, redisplay form
            return Page();
        }
        private async Task<UserProfile> EnsureUserProfileAsync(User user)
        {
            var profile = await _db.UserProfiles.FirstOrDefaultAsync(x => x.UserId == user.Id);
            if (profile != null)
            {
                return profile;
            }

            var employee = string.IsNullOrWhiteSpace(user.Email)
                ? null
                : await _db.Employees.FirstOrDefaultAsync(x => x.Email == user.Email);

            profile = new UserProfile
            {
                UserId = user.Id,
                EmployeeId = employee?.Id,
                DisplayNameOverride = employee?.DisplayName ?? user.Email ?? user.UserName,
                PreferredLanguage = "zh-TW",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };

            _db.UserProfiles.Add(profile);
            await _db.SaveChangesAsync();

            return profile;
        }

        private async Task EnsureDefaultUserRoleIfNoRoleAsync(User user)
        {
            var roles = await _userManager.GetRolesAsync(user);
            if (roles.Count > 0)
            {
                return;
            }

            const string defaultRoleName = "User";
            if (!await _roleManager.RoleExistsAsync(defaultRoleName))
            {
                await _roleManager.CreateAsync(new IdentityRole(defaultRoleName));
            }

            await _userManager.AddToRoleAsync(user, defaultRoleName);
        }

    }
}