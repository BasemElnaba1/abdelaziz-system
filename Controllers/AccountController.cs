using HossamFullAuth.Models;
using HossamFullAuth.Services.Accounts;
using HossamFullAuth.Security;
using HossamFullAuth.ViewModels;
using HossamFullAuth.ViewModels.Owner;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using System.Text;

namespace HossamFullAuth.Controllers
{
    public class AccountController : Controller
    {
        private readonly SignInManager<Users> signInManager;
        private readonly UserManager<Users> userManager;
        private readonly RoleManager<IdentityRole> roleManager;
        private readonly IOwnerAccountActivationService ownerAccountActivationService;

        public AccountController(
            SignInManager<Users> signInManager,
            UserManager<Users> userManager,
            RoleManager<IdentityRole> roleManager,
            IOwnerAccountActivationService ownerAccountActivationService)
        {
            this.signInManager = signInManager;
            this.userManager = userManager;
            this.roleManager = roleManager;
            this.ownerAccountActivationService = ownerAccountActivationService;
        }

        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = await userManager.FindByEmailAsync(model.Email);

            if (user != null)
            {
                var result = await signInManager.CheckPasswordSignInAsync(user, model.Password, lockoutOnFailure: false);

                if (result.Succeeded)
                {
                    await signInManager.SignInAsync(user, model.RememberMe);

                    var isAdmin = await userManager.IsInRoleAsync(user, ApplicationRoles.Admin);
                    var isEmployee = await userManager.IsInRoleAsync(user, ApplicationRoles.Employee);
                    var isOwner = await userManager.IsInRoleAsync(user, ApplicationRoles.Owner);

                    if (isAdmin || isEmployee)
                    {
                        return RedirectToAction("Index", "Dashboard");
                    }

                    if (isOwner)
                    {
                        return RedirectToAction("Index", "OwnerDashboard");
                    }

                    return RedirectToAction("Index", "Home");
                }
            }

            ModelState.AddModelError(string.Empty, "Invalid Login Attempt.");
            return View(model);
        }

        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var user = new Users
            {
                FullName = model.FullName,
                UserName = model.Email,
                NormalizedUserName = model.Email.ToUpper(),
                Email = model.Email,
                NormalizedEmail = model.Email.ToUpper()
            };

            var result = await userManager.CreateAsync(user, model.Password);

            if (result.Succeeded)
            {
                var roleExist = await roleManager.RoleExistsAsync(global::HossamFullAuth.Security.ApplicationRoles.User);

                if (!roleExist)
                {
                    var role = new IdentityRole(global::HossamFullAuth.Security.ApplicationRoles.User);
                    await roleManager.CreateAsync(role);
                }

                await userManager.AddToRoleAsync(user, global::HossamFullAuth.Security.ApplicationRoles.User);

                await signInManager.SignInAsync(user, isPersistent: false);
                return RedirectToAction("Login", "Account");
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        [HttpGet]
        public IActionResult VerifyEmail()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult VerifyEmail(VerifyEmailViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            // There is currently no configured Identity email sender. Never reveal
            // whether an account exists and never issue a reset based on email alone.
            ModelState.AddModelError(string.Empty,
                "Secure password-reset email delivery is not configured. Contact an administrator for a new activation link.");
            return View(model);
        }

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> ChangePassword()
        {
            var user = await userManager.GetUserAsync(User);
            if (user == null)
            {
                return Challenge();
            }

            if (await userManager.IsInRoleAsync(user, ApplicationRoles.Owner)
                && !await ownerAccountActivationService.IsUsableOwnerPortalUser(user.Id))
            {
                return Forbid();
            }

            return View(new ChangePasswordViewModel { Email = user.Email ?? string.Empty });
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordViewModel model)
        {
            if (!ModelState.IsValid)
            {
                ModelState.AddModelError("", "Something went wrong");
                return View(model);
            }

            var user = await userManager.GetUserAsync(User);

            if (user == null)
            {
                return Challenge();
            }

            if (await userManager.IsInRoleAsync(user, ApplicationRoles.Owner)
                && !await ownerAccountActivationService.IsUsableOwnerPortalUser(user.Id))
            {
                return Forbid();
            }

            model.Email = user.Email ?? string.Empty;
            var result = await userManager.ChangePasswordAsync(
                user,
                model.CurrentPassword,
                model.NewPassword);
            if (result.Succeeded)
            {
                await signInManager.RefreshSignInAsync(user);
                if (await userManager.IsInRoleAsync(user, ApplicationRoles.Owner))
                {
                    return RedirectToAction("Index", "OwnerDashboard");
                }

                return RedirectToAction("Index", "Home");
            }

            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Description);
            }

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await signInManager.SignOutAsync();
            return RedirectToAction("Login", "Account");
        }

        [HttpGet]
        public async Task<IActionResult> ActivateOwnerAccount(string? userId, string? code)
        {
            if (string.IsNullOrWhiteSpace(userId) || string.IsNullOrWhiteSpace(code))
            {
                return InvalidOwnerActivation(userId, code);
            }

            if (!TryDecodeActivationCode(code, out var token))
            {
                return InvalidOwnerActivation(userId, code);
            }

            if (!await ownerAccountActivationService.CanActivate(userId, token))
            {
                return InvalidOwnerActivation(userId, code);
            }

            return View(new ActivateOwnerAccountViewModel { UserId = userId, Code = code });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ActivateOwnerAccount(ActivateOwnerAccountViewModel model)
        {
            if (string.IsNullOrWhiteSpace(model.UserId) || string.IsNullOrWhiteSpace(model.Code))
            {
                return InvalidOwnerActivation(model.UserId, model.Code);
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            if (!TryDecodeActivationCode(model.Code, out var token))
            {
                return InvalidOwnerActivation(model.UserId, model.Code);
            }

            var result = await ownerAccountActivationService.Activate(model.UserId, token, model.NewPassword);
            if (!result.Succeeded)
            {
                if (result.Invalid)
                {
                    return InvalidOwnerActivation(model.UserId, model.Code);
                }

                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error);
                }
                return View(model);
            }
            return RedirectToAction(nameof(Login));
        }

        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        private ViewResult InvalidOwnerActivation(string? userId, string? code) =>
            View(nameof(ActivateOwnerAccount), new ActivateOwnerAccountViewModel
            {
                IsInvalid = true,
                UserId = userId ?? string.Empty,
                Code = code ?? string.Empty
            });

        private static bool TryDecodeActivationCode(string code, out string token)
        {
            try
            {
                token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code));
                return !string.IsNullOrWhiteSpace(token);
            }
            catch (FormatException)
            {
                token = string.Empty;
                return false;
            }
            catch (ArgumentException)
            {
                token = string.Empty;
                return false;
            }
        }

    }
}
