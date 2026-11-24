using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using TaskManagerLE.Authorization;
using TaskManagerLE.Models;
using TaskManagerLE.Models.Enums;
using TaskManagerLE.ViewModels;

namespace TaskManagerLE.Controllers;

// Signing in and out, registering and resetting a forgotten password. The signed-in user's own
// details and password are in ProfileController.
// Signed-in by default, like the other controllers. The pages a signed-out visitor needs
// (log in, register, reset password, ...) opt out with [AllowAnonymous].
[Authorize]
public class AccountController(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    IEmailSender emailSender,
    ILogger<AccountController> logger) : Controller
{
    [HttpGet]
    [AllowAnonymous]
    public IActionResult Login(string? returnUrl = null)
    {
        // Already signed in (e.g. a second tab): go straight where the login was meant to lead.
        if (User.Identity?.IsAuthenticated == true)
            return this.RedirectToLocal(returnUrl, RedirectToAction(nameof(HomeController.Index), "Home"));

        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        // An "@" means the user typed an email; otherwise it's a username.
        // Trim so a pasted value with stray spaces still matches.
        var usernameOrEmail = model.UsernameOrEmail.Trim();

        var user = usernameOrEmail.Contains('@')
            ? await userManager.FindByEmailAsync(usernameOrEmail)
            : await userManager.FindByNameAsync(usernameOrEmail);

        if (user is null)
            return LoginFailed(model, "Invalid username or password. Please try again.");

        var result = await signInManager.PasswordSignInAsync(user.UserName!, model.Password, model.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
            return this.RedirectToLocal(model.ReturnUrl, RedirectToAction(nameof(HomeController.Index), "Home"));

        // Same message for a wrong username and a wrong password, so the form doesn't reveal which accounts exist.
        var errorMessage = result.IsLockedOut
            ? "Account locked. Try again later."
            : "Invalid username or password. Please try again.";

        return LoginFailed(model, errorMessage);
    }

    // string.Empty = an error for the whole form; Login.cshtml shows it above the inputs.
    private ViewResult LoginFailed(LoginViewModel model, string message)
    {
        ModelState.AddModelError(string.Empty, message);
        return View(nameof(Login), model);
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult Register()
    {
        if (User.Identity?.IsAuthenticated == true)
            return RedirectToAction(nameof(HomeController.Index), "Home");

        return View(new RegisterViewModel());
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel model)
    {
        // Trim like Login and Profile do, so " bob " is saved as "bob". The attributes already ran on the
        // untrimmed text during model binding, so clear those two results and validate again: otherwise
        // "  ab  " would pass the length check and then be saved as the too-short "ab".
        // (?. because an empty field is bound as null, even though the property isn't nullable.)
        model.UserName = model.UserName?.Trim() ?? string.Empty;
        model.Email = model.Email?.Trim() ?? string.Empty;
        ModelState.ClearValidationState(nameof(RegisterViewModel.UserName));
        ModelState.ClearValidationState(nameof(RegisterViewModel.Email));
        TryValidateModel(model);

        var user = new ApplicationUser
        {
            UserName = model.UserName,
            Email = model.Email,
        };

        // Run Identity's checks before the IsValid test so every problem shows at once,
        // not just the ones the form's own attributes caught.
        await AddIdentityValidationErrorsAsync(user, model.Password);

        if (!ModelState.IsValid)
            return View(model);

        // CreateAsync validates again, which still covers two people picking the same name at once.
        var registerResult = await userManager.CreateAsync(user, model.Password);

        if (!registerResult.Succeeded) {
            AddRegisterErrors(registerResult);
            return View(model);
        }

        var roleResult = await userManager.AddToRoleAsync(user, Roles.User);
        if (!roleResult.Succeeded) {
            await userManager.DeleteAsync(user);
            ModelState.AddModelError(string.Empty, "We couldn't finish setting up your account. Please try again later.");
            return View(model);
        }

        await signInManager.SignInAsync(user, isPersistent: false);
        return RedirectToAction(nameof(HomeController.Index), "Home");
    }

    // UserManager exposes the same validators CreateAsync uses, so we can run them without saving anything.
    private async Task AddIdentityValidationErrorsAsync(ApplicationUser user, string password)
    {
        foreach (var validator in userManager.UserValidators)
            AddRegisterErrors(await validator.ValidateAsync(userManager, user));

        await userManager.AddPasswordRuleErrorsAsync(user, password, AddRegisterErrors);
    }

    private void AddRegisterErrors(IdentityResult result) =>
        ModelState.AddIdentityErrors(result,
            userNameField: nameof(RegisterViewModel.UserName),
            emailField: nameof(RegisterViewModel.Email),
            passwordField: nameof(RegisterViewModel.Password));

    // Logging out a tab that is already signed out should still work, not bounce to the login page.
    // [AllowAnonymous] gets that request past [Authorize], but [ValidateAntiForgeryToken] would still reject it:
    // the old tab's token was issued to the signed-in user, and the request now comes from nobody, so it's a 400.
    // So the token is checked here instead, only while someone is signed in. That's the only case where a forged
    // logout could do anything. For a visitor who's already signed out there's nothing to undo, so skipping it is safe.
    [HttpPost]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<IActionResult> Logout([FromServices] IAntiforgery antiforgery, string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true && !await antiforgery.IsRequestValidAsync(HttpContext))
            return BadRequest();

        await signInManager.SignOutAsync();

        return this.RedirectToLocal(returnUrl, RedirectToAction(nameof(HomeController.Index), "Home"));
    }

    [HttpGet]
    [AllowAnonymous]
    // email: filled in by "Send it again" on CheckEmail, so the user can fix a typo instead of retyping it all.
    public IActionResult ForgotPassword(string? email = null) =>
        View(new ForgotPasswordViewModel { Email = email ?? string.Empty });

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var user = await userManager.FindByEmailAsync(model.Email.Trim());
        if (user is not null) {
            var code = await userManager.GeneratePasswordResetTokenAsync(user);
            string link = this.EmailLink(nameof(ResetPassword), new { email = user.Email }, code, "clicking here");

            // A failure is logged but not shown: showing an error only for real accounts would reveal
            // which emails have one, which the same-page-either-way rule below exists to prevent.
            await emailSender.TrySendEmailAsync(logger,
                user.Email!,
                "Reset your password",
                $"Reset your password by {link}.");
        }

        // Same page whether or not the email exists, so nobody can use this form to find out who has an account.
        // A redirect to the GET page (Post/Redirect/Get), not View(): otherwise refreshing the page would
        // re-send this POST and email another reset link.
        return RedirectToAction(nameof(CheckEmail), new { email = model.Email.Trim() });
    }

    [HttpGet]
    [AllowAnonymous]
    // "model:" is needed: View(email) would pick the View(string viewName) overload and look for a
    // view named after the email address.
    public IActionResult CheckEmail(string email) => View(model: email);

    [HttpGet]
    [AllowAnonymous]
    public IActionResult ResetPassword(string? email, string? code)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(code))
            return BadRequest();

        var token = AccountEmailExtensions.DecodeToken(code);
        if (token is null)
            return BadRequest();

        // The query string was already bound into ModelState (with the still-encoded code), and tag helpers
        // like asp-for prefer ModelState over the model. Clear it so the hidden field gets the decoded token.
        ModelState.Clear();

        return View(new ResetPasswordViewModel { Email = email, Code = token });
    }

    [HttpPost]
    [AllowAnonymous]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        // Trim like Login and ForgotPassword do, so the lookup matches the same account they would.
        var user = string.IsNullOrWhiteSpace(model.Email) ? null : await userManager.FindByEmailAsync(model.Email.Trim());

        // Same idea as Register: check the password rules before the IsValid test, so a rule error
        // and a "doesn't match" error show together instead of one hiding the other.
        if (user is not null)
            await userManager.AddPasswordRuleErrorsAsync(user, model.Password, AddResetPasswordErrors);

        if (!ModelState.IsValid)
            return View(model);

        if (user is null)
            return ResetPasswordDone(); // don't reveal that the email doesn't exist

        var result = await userManager.ResetPasswordAsync(user, model.Code, model.Password);
        if (result.Succeeded)
            return ResetPasswordDone();

        // An old or already-used link gives the same code either way; one friendly message covers both.
        if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken)))
            ModelState.AddModelError(string.Empty, "This reset link is invalid or has expired. Please request a new one.");
        else
            AddResetPasswordErrors(result);

        return View(model);
    }

    // Password-rule errors go under the Password field, like on Register.
    private void AddResetPasswordErrors(IdentityResult result) =>
        ModelState.AddIdentityErrors(result, passwordField: nameof(ResetPasswordViewModel.Password));

    private RedirectToActionResult ResetPasswordDone()
    {
        this.ShowToast(ToastKind.Success, "Password reset", "You can log in now.");
        return RedirectToAction(nameof(Login));
    }

    [HttpGet]
    [AllowAnonymous]
    public IActionResult AccessDenied(string? returnUrl = null)
    {
        Response.StatusCode = StatusCodes.Status403Forbidden;

        // The cookie handler redirects here with ?ReturnUrl=<the page that was blocked>.
        ViewData["BlockedPath"] = returnUrl;
        return View();
    }
}
