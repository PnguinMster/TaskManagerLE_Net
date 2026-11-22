using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.WebUtilities;

namespace TaskManagerLE.Controllers;

// The emails AccountController and ProfileController send: a link carrying an Identity token
// (reset password, confirm a new email), and the action the link opens decodes it again.
public static class AccountEmailExtensions
{
    // Builds an <a> tag to one of the calling controller's actions, with token added as ?code=.
    // The link must be absolute (protocol: Request.Scheme), since it's opened from a mail app, not from
    // a page on this site. Both parts are HTML-encoded: the URL holds user input (e.g. the new email
    // address), which must not become markup.
    public static string EmailLink(
        this Controller controller,
        string action,
        object routeValues,
        string token,
        string linkText)
    {
        var values = new RouteValueDictionary(routeValues) { ["code"] = EncodeToken(token) };
        // A null controller name means the controller handling this request.
        string url = controller.Url.Action(action, null, values, controller.Request.Scheme)!;
        return $"<a href='{HtmlEncoder.Default.Encode(url)}'>{HtmlEncoder.Default.Encode(linkText)}</a>";
    }

    // The mail server can fail (wrong app password, timeout, provider down). Catch it here so the user
    // gets a clear message instead of the error page, and log it so the real cause can be found.
    // Catching every Exception is deliberate: SMTP can throw many unrelated types (socket, auth, protocol).
    public static async Task<bool> TrySendEmailAsync(
        this IEmailSender emailSender,
        ILogger logger,
        string email,
        string subject,
        string htmlMessage)
    {
        try {
            await emailSender.SendEmailAsync(email, subject, htmlMessage);
            return true;
        }
        catch (Exception ex) {
            logger.LogError(ex, "Sending the email \"{Subject}\" failed.", subject);
            return false;
        }
    }

    // Identity tokens can contain '+', '/' and '=', which get mangled in a URL. Links carry them
    // Base64Url-encoded instead, and the action that receives the link decodes them back.
    private static string EncodeToken(string token) =>
        WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    // Returns null when the code isn't valid Base64Url (e.g. the link was cut short or edited).
    public static string? DecodeToken(string encodedToken)
    {
        try {
            return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(encodedToken));
        }
        catch (FormatException) {
            return null;
        }
    }
}
