using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using TaskManagerLE.Models;
using TaskManagerLE.Models.Enums;
using TaskManagerLE.ViewModels;

namespace TaskManagerLE.Controllers;

// The signed-in user's own account: details, password, and the link that confirms a new email.
// Signing in, registering and password resets live in AccountController.
[Authorize]
public class ProfileController(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    IEmailSender emailSender,
    ILogger<ProfileController> logger) : Controller
{
    // Both forms check the current password themselves (before Identity does), so they share the wording.
    private const string WrongCurrentPasswordMessage = "The current password is incorrect.";

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
            return Challenge();

        return ProfileView(user);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ProfileViewModel model)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
            return Challenge();

        if (!ModelState.IsValid)
            return ProfileView(user, model);

        var passwordValid = await userManager.CheckPasswordAsync(user, model.CurrentPassword);
        if (!passwordValid) {
            ModelState.AddModelError(nameof(model.CurrentPassword), WrongCurrentPasswordMessage);
            return ProfileView(user, model);
        }

        var newUserName = model.NewUserName.Trim();
        var newEmail = model.NewEmail.Trim();

        var userNameChanged = !string.Equals(user.UserName, newUserName, StringComparison.Ordinal);
        var emailChanged = !string.Equals(user.Email, newEmail, StringComparison.OrdinalIgnoreCase);

        // Check the email is free before changing anything, so a rejected email doesn't leave
        // the username half-saved. (Identity would only catch this later, when the link is clicked.)
        if (emailChanged) {
            var emailOwner = await userManager.FindByEmailAsync(newEmail);
            if (emailOwner is not null && emailOwner.Id != user.Id) {
                ModelState.AddModelError(nameof(model.NewEmail), "That email address is already in use.");
                return ProfileView(user, model);
            }
        }

        if (userNameChanged) {
            var result = await userManager.SetUserNameAsync(user, newUserName);
            if (!result.Succeeded) {
                ModelState.AddIdentityErrors(result, userNameField: nameof(ProfileViewModel.NewUserName));
                return ProfileView(user, model);
            }
        }

        if (emailChanged) {
            var code = await userManager.GenerateChangeEmailTokenAsync(user, newEmail);
            string link = this.EmailLink(nameof(ConfirmEmailChange),
                new { userId = user.Id, email = newEmail }, code, "clicking here");

            bool sent = await emailSender.TrySendEmailAsync(logger,
                newEmail,
                "Confirm your new email address",
                $"Confirm your new email address by {link}.");

            // The username (if changed) is already saved at this point, so say so either way.
            if (userNameChanged)
                this.ShowToast(ToastKind.Success, "Username saved");

            // The email stays the old one until the link is opened, so say which address is waiting.
            if (sent)
                this.ShowToast(ToastKind.Info, "Confirmation link sent",
                    $"We sent a link to {newEmail}. Your email changes once you open it.");
            else
                this.ShowToast(ToastKind.Error, "Email not changed",
                    "We couldn't send the confirmation link. Please try again later.");
        }
        else {
            this.ShowToast(ToastKind.Success, "Profile saved");
        }

        await signInManager.RefreshSignInAsync(user);
        return RedirectToAction(nameof(Index));
    }

    // The password card's fields are named "ChangePassword.NewPassword" etc. (it is nested inside
    // ProfileViewModel on the page). Bind(Prefix) tells the model binder to read them under that name.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ChangePassword(
        [Bind(Prefix = nameof(ProfileViewModel.ChangePassword))] ChangePasswordViewModel model)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
            return Challenge();

        // Same idea as Register/ResetPassword: check the rules before the IsValid test so every
        // problem shows together instead of one hiding the other.
        await userManager.AddPasswordRuleErrorsAsync(user, model.NewPassword, AddChangePasswordErrors);

        if (!string.IsNullOrEmpty(model.CurrentPassword)
            && !await userManager.CheckPasswordAsync(user, model.CurrentPassword)) {
            ModelState.AddModelError(
                $"{nameof(ProfileViewModel.ChangePassword)}.{nameof(ChangePasswordViewModel.CurrentPassword)}",
                WrongCurrentPasswordMessage);
        }

        // The password fields are never sent back to the browser, only the error messages.
        if (!ModelState.IsValid)
            return ProfileView(user, changePassword: model);

        var result = await userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
        if (!result.Succeeded) {
            AddChangePasswordErrors(result);
            return ProfileView(user, changePassword: model);
        }

        // Changing the password rotates the security stamp; refreshing keeps this user signed in.
        await signInManager.RefreshSignInAsync(user);
        this.ShowToast(ToastKind.Success, "Password changed");
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [AllowAnonymous] // opened from the email, possibly in a browser that isn't signed in
    public async Task<IActionResult> ConfirmEmailChange(
        string userId,
        string email,
        string code)
    {
        if (string.IsNullOrWhiteSpace(userId) ||
            string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(code)) {
            return BadRequest();
        }

        var user = await userManager.FindByIdAsync(userId);
        if (user is null)
            return NotFound();

        var token = AccountEmailExtensions.DecodeToken(code);
        if (token is null)
            return BadRequest();

        var result = await userManager.ChangeEmailAsync(user, email, token);
        if (!result.Succeeded) {
            this.ShowToast(ToastKind.Error, "Email not changed",
                "We couldn't confirm that email change. Please request it again.");
            return RedirectToAction(nameof(Index));
        }

        // ChangeEmailAsync rotates the security stamp, which would sign this user out. Refresh only if
        // the person opening the link is that same signed-in user, so the link can't sign anyone in.
        if (userManager.GetUserId(User) == user.Id)
            await signInManager.RefreshSignInAsync(user);

        this.ShowToast(ToastKind.Success, "Email confirmed", $"Your email is now {email}.");
        return RedirectToAction(nameof(Index));
    }

    // Shows the Profile page. posted is the details form as the user sent it, re-shown with its errors;
    // without it, the edit fields start at the current values. The read-only parts of the page (current
    // name, email, member since) aren't posted back, so they're always filled from the user.
    private ViewResult ProfileView(
        ApplicationUser user,
        ProfileViewModel? posted = null,
        ChangePasswordViewModel? changePassword = null)
    {
        var model = posted ?? new ProfileViewModel
        {
            NewUserName = user.UserName ?? string.Empty,
            NewEmail = user.Email ?? string.Empty
        };

        model.UserName = user.UserName ?? string.Empty;
        model.Email = user.Email ?? string.Empty;
        model.MemberSinceUtc = user.CreatedAtUtc;
        if (changePassword is not null)
            model.ChangePassword = changePassword;

        return View(nameof(Index), model);
    }

    // Form-level errors use the key "ChangePassword", not string.Empty: the details card on the same
    // page shows string.Empty errors, and a password error must only show on the password card.
    private void AddChangePasswordErrors(IdentityResult result) =>
        ModelState.AddIdentityErrors(result,
            passwordField: nameof(ChangePasswordViewModel.NewPassword),
            currentPasswordField: nameof(ChangePasswordViewModel.CurrentPassword),
            prefix: nameof(ProfileViewModel.ChangePassword));
}
