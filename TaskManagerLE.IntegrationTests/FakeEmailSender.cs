using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Identity.UI.Services;

namespace TaskManagerLE.IntegrationTests;

// Replaces the app's email sender in tests (see TestAppFactory): instead of sending or logging,
// it keeps every email so a test can check it was sent and open the link inside it.
public sealed class FakeEmailSender : IEmailSender
{
    // Thread-safe, because the app handles requests on whatever thread is free. The emails of all the
    // tests in one class end up here (one app per class), so look them up by recipient with SentTo.
    private readonly ConcurrentQueue<SentEmail> _sent = new();

    public Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        _sent.Enqueue(new SentEmail(email, subject, htmlMessage));
        return Task.CompletedTask;
    }

    // Test users get unique emails (TestData.CreateUserAsync), so this only finds the current test's emails.
    public IReadOnlyList<SentEmail> SentTo(string email) =>
        _sent.Where(e => string.Equals(e.To, email, StringComparison.OrdinalIgnoreCase)).ToList();
}

public sealed partial record SentEmail(string To, string Subject, string HtmlMessage)
{
    // The link's path and query (e.g. "/Account/ResetPassword?email=...&code=..."), ready to pass to
    // HttpClient.GetAsync. The app builds an absolute link (AccountEmailExtensions.EmailLink), but the
    // test client already points at the test server, so only the part after the host is needed.
    public string LinkPathAndQuery()
    {
        Match match = LinkRegex().Match(HtmlMessage);
        if (!match.Success)
            throw new InvalidOperationException($"No link found in the email \"{Subject}\".");

        // EmailLink HTML-encodes the URL ("&" becomes "&amp;"), so decode it like a mail app would.
        var url = new Uri(WebUtility.HtmlDecode(match.Groups[1].Value));
        return url.PathAndQuery;
    }

    // Matches the tag EmailLink renders: <a href='...'>
    [GeneratedRegex("href='([^']+)'")]
    private static partial Regex LinkRegex();
}
