using System.ComponentModel.DataAnnotations;

namespace TaskManagerLE.Services;

// Bound from the "Smtp" config section (options pattern). Keep Password out of committed files:
// use user-secrets locally, or the Smtp__Password environment variable on the host.
// The attributes are checked at startup (ValidateOnStart in Program.cs).
public class SmtpOptions
{
    public const string SectionName = "Smtp";

    [Required]
    public string Host { get; set; } = "";

    [Range(1, 65535)]
    public int Port { get; set; } = 587;

    [Required]
    public string UserName { get; set; } = "";

    [Required]
    public string Password { get; set; } = "";

    [Required, EmailAddress]
    public string FromAddress { get; set; } = "";

    [Required]
    public string FromName { get; set; } = "TaskManagerLE";
}
