using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using TaskManagerLE.Models;

namespace TaskManagerLE.Controllers;

// Shared by AccountController and ProfileController, whose forms all show Identity's errors.
public static class IdentityErrorExtensions
{
    // Identity reports problems as error codes (e.g. "PasswordTooShort"). Attaching each one to the
    // matching field key lets the asp-validation-for span under that field display it. Each form passes
    // the names of the fields it has; codes with no matching field go to the form-level summary.
    // prefix is for a form nested inside a bigger view model (keys become "Prefix.Field").
    public static void AddIdentityErrors(
        this ModelStateDictionary modelState,
        IdentityResult result,
        string? userNameField = null,
        string? emailField = null,
        string? passwordField = null,
        string? currentPasswordField = null,
        string prefix = "")
    {
        foreach (var error in result.Errors) {
            string? field = error.Code switch
            {
                nameof(IdentityErrorDescriber.PasswordMismatch) when currentPasswordField is not null => currentPasswordField,
                // All the password-rule codes start with "Password" (PasswordTooShort, PasswordRequiresDigit, ...).
                var code when code.StartsWith("Password") => passwordField,
                nameof(IdentityErrorDescriber.DuplicateUserName) or nameof(IdentityErrorDescriber.InvalidUserName) => userNameField,
                nameof(IdentityErrorDescriber.DuplicateEmail) or nameof(IdentityErrorDescriber.InvalidEmail) => emailField,
                _ => null
            };

            string key = (prefix, field) switch
            {
                ("", null) => string.Empty,
                ("", _) => field,
                (_, null) => prefix,
                _ => $"{prefix}.{field}"
            };

            // The form's attributes already reported this field (e.g. blank or bad format); skip
            // Identity's duplicate of that. Password is exempt: it can break several rules at once.
            if (field is not null && field != passwordField
                && modelState.GetFieldValidationState(key) == ModelValidationState.Invalid)
                continue;

            modelState.AddModelError(key, error.Description);
        }
    }

    // UserManager exposes the same password validators that create/change/reset use, so we can run
    // them without saving anything. An empty password is already reported by [Required]; skip it so
    // rule errors don't pile on top. addErrors decides which field keys the errors go under.
    public static async Task AddPasswordRuleErrorsAsync(
        this UserManager<ApplicationUser> userManager,
        ApplicationUser user,
        string password,
        Action<IdentityResult> addErrors)
    {
        if (string.IsNullOrEmpty(password))
            return;

        foreach (var validator in userManager.PasswordValidators)
            addErrors(await validator.ValidateAsync(userManager, user, password));
    }
}
