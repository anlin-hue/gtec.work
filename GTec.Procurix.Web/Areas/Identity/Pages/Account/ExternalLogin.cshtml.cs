// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.
#nullable disable

using System;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Threading.Tasks;
using GTec.Domain.Entities;
using GTec.Domain.Identity;
using GTec.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace GTec.Procurix.Web.Areas.Identity.Pages.Account
{
    [AllowAnonymous]
    public class ExternalLoginModel : PageModel
    {
        private readonly SignInManager<User> _signInManager;
        private readonly UserManager<User> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ApplicationDbContext _db;
        private readonly ILogger<ExternalLoginModel> _logger;
        private readonly IConfiguration _configuration;

        public ExternalLoginModel(
            SignInManager<User> signInManager,
            UserManager<User> userManager,
            RoleManager<IdentityRole> roleManager,
            ApplicationDbContext db,
            ILogger<ExternalLoginModel> logger,
            IConfiguration configuration)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _roleManager = roleManager;
            _db = db;
            _logger = logger;
            _configuration = configuration;
        }

        [BindProperty]
        public InputModel Input { get; set; }

        public string ProviderDisplayName { get; set; }
        public string ReturnUrl { get; set; }

        [TempData]
        public string ErrorMessage { get; set; }

        public class InputModel
        {
            [Required]
            [EmailAddress]
            public string Email { get; set; }
        }

        public IActionResult OnGet() => RedirectToPage("./Login");

        public IActionResult OnPost(string provider, string returnUrl = null)
        {
            var redirectUrl = Url.Page("./ExternalLogin", pageHandler: "Callback", values: new { returnUrl });
            var properties = _signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
            return new ChallengeResult(provider, properties);
        }

        public async Task<IActionResult> OnGetCallbackAsync(string returnUrl = null, string remoteError = null)
        {
            returnUrl ??= Url.Content("~/");

            if (!string.IsNullOrWhiteSpace(remoteError))
            {
                ErrorMessage = $"Google Workspace 登入失敗：{remoteError}";
                _logger.LogWarning("Google external login returned remoteError: {RemoteError}", remoteError);
                return RedirectToPage("./Login", new { ReturnUrl = returnUrl, localLogin = true });
            }

            var info = await _signInManager.GetExternalLoginInfoAsync();
            if (info == null)
            {
                ErrorMessage = "Google Workspace 登入資訊無法讀取，請重新登入。";
                _logger.LogWarning("GetExternalLoginInfoAsync returned null. External cookie/correlation state was not available.");
                return RedirectToPage("./Login", new { ReturnUrl = returnUrl, localLogin = true });
            }

            var email = GetClaimValue(info.Principal, ClaimTypes.Email, "email")?.Trim();
            if (string.IsNullOrWhiteSpace(email))
            {
                ErrorMessage = "Google Workspace 登入成功，但無法取得 Email。";
                _logger.LogWarning("Google external login did not return email. Provider: {Provider}, ProviderKey: {ProviderKey}", info.LoginProvider, info.ProviderKey);
                return RedirectToPage("./Login", new { ReturnUrl = returnUrl, localLogin = true });
            }

            var hostedDomain = _configuration["Authentication:Google:HostedDomain"];
            if (!IsAllowedHostedDomain(email, info.Principal, hostedDomain))
            {
                ErrorMessage = $"此系統僅允許 {hostedDomain} 網域帳號登入。";
                _logger.LogWarning("Blocked Google Workspace login because email {Email} is not in hosted domain {HostedDomain}.", email, hostedDomain);
                return RedirectToPage("./Login", new { ReturnUrl = returnUrl, localLogin = true });
            }

            var displayName = GetClaimValue(info.Principal, ClaimTypes.Name, "name") ?? email;
            var pictureUrl = GetClaimValue(info.Principal, "picture");

            var user = await _userManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey);
            if (user == null)
            {
                user = await _userManager.FindByEmailAsync(email);

                if (user == null)
                {
                    user = new User
                    {
                        UserName = email,
                        Email = email,
                        EmailConfirmed = true
                    };

                    var createResult = await _userManager.CreateAsync(user);
                    if (!createResult.Succeeded)
                    {
                        ErrorMessage = "Google Workspace 登入成功，但建立系統使用者失敗。";
                        foreach (var error in createResult.Errors)
                        {
                            _logger.LogError("Create AspNetUsers failed. Email: {Email}. Code: {Code}. Description: {Description}", email, error.Code, error.Description);
                        }

                        await _signInManager.SignOutAsync();
                        return RedirectToPage("./Login", new { ReturnUrl = returnUrl, localLogin = true });
                    }

                    _logger.LogInformation("Created AspNetUsers record for Google Workspace user {Email}. UserId: {UserId}", email, user.Id);
                }
                else
                {
                    await UpdateIdentityEmailFieldsAsync(user, email);
                }

                var addLoginResult = await _userManager.AddLoginAsync(user, info);
                if (!addLoginResult.Succeeded)
                {
                    ErrorMessage = "Google Workspace 登入成功，但綁定外部登入資料失敗。";
                    foreach (var error in addLoginResult.Errors)
                    {
                        _logger.LogError("Add AspNetUserLogins failed. Email: {Email}. Provider: {Provider}. ProviderKey: {ProviderKey}. Code: {Code}. Description: {Description}",
                            email,
                            info.LoginProvider,
                            info.ProviderKey,
                            error.Code,
                            error.Description);
                    }

                    await _signInManager.SignOutAsync();
                    return RedirectToPage("./Login", new { ReturnUrl = returnUrl, localLogin = true });
                }

                _logger.LogInformation("Linked Google login to AspNetUsers. Email: {Email}. UserId: {UserId}. Provider: {Provider}", email, user.Id, info.LoginProvider);
            }
            else
            {
                await UpdateIdentityEmailFieldsAsync(user, email);
            }

            var profile = await EnsureUserProfileAsync(user, email, displayName, pictureUrl);
            await EnsureDefaultUserRoleIfNoRoleAsync(user);
            if (!profile.IsActive)
            {
                ErrorMessage = "此系統帳號目前已停用，請洽系統管理員。";
                _logger.LogWarning("Blocked inactive UserProfile login. Email: {Email}. UserId: {UserId}", email, user.Id);
                await _signInManager.SignOutAsync();
                return RedirectToPage("./Login", new { ReturnUrl = returnUrl, localLogin = true });
            }

            await _signInManager.SignInAsync(user, isPersistent: false, authenticationMethod: info.LoginProvider);
            await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);

            _logger.LogInformation("Google Workspace user {Email} signed in with AspNetUsers.Id {UserId}.", email, user.Id);
            return LocalRedirect(returnUrl);
        }

        public IActionResult OnPostConfirmationAsync(string returnUrl = null)
        {
            return RedirectToPage("./Login", new { ReturnUrl = returnUrl });
        }

        private async Task UpdateIdentityEmailFieldsAsync(User user, string email)
        {
            var changed = false;

            if (!string.Equals(user.Email, email, StringComparison.OrdinalIgnoreCase))
            {
                user.Email = email;
                changed = true;
            }

            if (!string.Equals(user.UserName, email, StringComparison.OrdinalIgnoreCase))
            {
                user.UserName = email;
                changed = true;
            }

            if (!user.EmailConfirmed)
            {
                user.EmailConfirmed = true;
                changed = true;
            }

            if (!changed)
            {
                return;
            }

            var updateResult = await _userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                foreach (var error in updateResult.Errors)
                {
                    _logger.LogWarning("Update AspNetUsers email fields failed. UserId: {UserId}. Email: {Email}. Code: {Code}. Description: {Description}",
                        user.Id,
                        email,
                        error.Code,
                        error.Description);
                }
            }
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

        private async Task<UserProfile> EnsureUserProfileAsync(User user, string email, string displayName, string pictureUrl)
        {
            var now = DateTime.UtcNow;
            var employee = await FindEmployeeByEmailAsync(email);
            var profile = await _db.UserProfiles.FirstOrDefaultAsync(x => x.UserId == user.Id);

            if (profile == null)
            {
                profile = new UserProfile
                {
                    UserId = user.Id,
                    EmployeeId = employee?.Id,
                    DisplayNameOverride = displayName,
                    AvatarUrl = pictureUrl,
                    IsActive = true,
                    CreatedAt = now
                };

                _db.UserProfiles.Add(profile);
            }
            else
            {
                if (profile.EmployeeId == null && employee != null)
                {
                    profile.EmployeeId = employee.Id;
                }

                if (string.IsNullOrWhiteSpace(profile.DisplayNameOverride))
                {
                    profile.DisplayNameOverride = displayName;
                }

                if (!string.IsNullOrWhiteSpace(pictureUrl))
                {
                    profile.AvatarUrl = pictureUrl;
                }

                profile.UpdatedAt = now;
            }

            await _db.SaveChangesAsync();
            return profile;
        }

        private async Task<Employee> FindEmployeeByEmailAsync(string email)
        {
            var normalizedEmail = email.Trim();

            return await _db.Employees
                .FirstOrDefaultAsync(x => x.Email == normalizedEmail);
        }

        private static string GetClaimValue(ClaimsPrincipal principal, params string[] claimTypes)
        {
            foreach (var claimType in claimTypes)
            {
                var value = principal.FindFirstValue(claimType);
                if (!string.IsNullOrWhiteSpace(value))
                {
                    return value;
                }
            }

            return null;
        }

        private static bool IsAllowedHostedDomain(string email, ClaimsPrincipal principal, string hostedDomain)
        {
            if (string.IsNullOrWhiteSpace(hostedDomain))
            {
                return true;
            }

            var hostedDomainClaim = GetClaimValue(principal, "hd");
            if (!string.IsNullOrWhiteSpace(hostedDomainClaim) &&
                string.Equals(hostedDomainClaim, hostedDomain, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }

            return email.EndsWith("@" + hostedDomain, StringComparison.OrdinalIgnoreCase);
        }
    }
}
