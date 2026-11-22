using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using TaskManagerLE.Models;

namespace TaskManagerLE.ViewModels;

public class ProfileViewModel
{
    public string UserName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public DateTime MemberSinceUtc { get; set; }

    [Required(ErrorMessage = "Enter a username.")]
    [StringLength(UserConstraints.UserNameMaxLength, MinimumLength = UserConstraints.UserNameMinLength,
        ErrorMessage = "Username must be between {2} and {1} characters.")]
    [Display(Name = "Username")]
    public string NewUserName { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your email address.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [MaxLength(UserConstraints.EmailMaxLength, ErrorMessage = "Email can be at most {1} characters.")]
    [Display(Name = "Email")]
    public string NewEmail { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your current password.")]
    [DataType(DataType.Password)]
    [Display(Name = "Current password")]
    public string CurrentPassword { get; set; } = string.Empty;

    // Lets the page render the change-password card from this one model. [ValidateNever] stops the
    // details form (which doesn't post these fields) from failing on the nested [Required] rules.
    [ValidateNever]
    public ChangePasswordViewModel ChangePassword { get; set; } = new();
}
