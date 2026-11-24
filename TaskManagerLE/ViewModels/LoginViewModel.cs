using System.ComponentModel.DataAnnotations;

namespace TaskManagerLE.ViewModels;

public class LoginViewModel
{
    [Required(ErrorMessage = "Enter your username or email.")]
    [Display(Name = "Username or Email")]
    public string UsernameOrEmail { get; set; } = string.Empty;

    [Required(ErrorMessage = "Enter your password.")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Remember me")]
    public bool RememberMe { get; set; }

    // The page to go to after logging in: the ?ReturnUrl= the cookie handler adds when it sends a signed-out
    // visitor here (see LoginPath in Program.cs). A hidden field in the form keeps it through a failed attempt.
    // AccountController only follows it when it's local (RedirectToLocal), so a crafted link can't
    // send the user to another site.
    public string? ReturnUrl { get; set; }
}
