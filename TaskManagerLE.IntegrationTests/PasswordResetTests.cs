using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Testing;
using TaskManagerLE.Models;

namespace TaskManagerLE.IntegrationTests;

// Forgot password → email with a link → Reset password, the way a signed-out user goes through it.
// Emails are caught by FakeEmailSender (factory.Emails) instead of being sent.
// All tests in this class share one app and database, so each test creates its own users.
public partial class PasswordResetTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    private const string OldPassword = "OldPass1word";
    private const string NewPassword = "NewPass1word";
    private const string InvalidLinkMessage = "This reset link is invalid or has expired. Please request a new one.";

    [Fact]
    public async Task ForgotPassword_UnknownEmail_RedirectsToCheckEmailAndSendsNothing()
    {
        // Arrange
        HttpClient client = CreateSignedOutClient();
        string unknownEmail = $"nobody_{Guid.NewGuid():N}@example.com";

        // Act
        HttpResponseMessage response = await client.PostFormSignedOutAsync("/Account/ForgotPassword",
            new() { ["Email"] = unknownEmail });

        // Assert: the same CheckEmail page a real account gets (see ResetPassword_LinkFromEmail_ChangesPassword),
        // so the form can't be used to find out who has an account. But no email goes out.
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/CheckEmail", response.Headers.Location?.OriginalString);
        Assert.Empty(factory.Emails.SentTo(unknownEmail));
    }

    [Fact]
    public async Task ResetPassword_LinkFromEmail_ChangesPassword()
    {
        // Arrange
        ApplicationUser user = await factory.CreateUserWithPasswordAsync("alice", OldPassword);
        HttpClient client = CreateSignedOutClient();
        Dictionary<string, string> resetForm = await OpenResetFormFromEmailAsync(client, user.Email!);

        // Act
        HttpResponseMessage response = await SubmitResetFormAsync(client, resetForm);

        // Assert: off to the login page, and Identity now accepts only the new password.
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Account/Login", response.Headers.Location?.OriginalString);
        Assert.True(await factory.CheckPasswordAsync(user.Id, NewPassword));
        Assert.False(await factory.CheckPasswordAsync(user.Id, OldPassword));
    }

    [Fact]
    public async Task ResetPassword_UsedTwice_ShowsInvalidLinkError()
    {
        // Arrange: the link has already been used once. Resetting changes the user's security stamp,
        // which is what makes Identity reject the old token.
        ApplicationUser user = await factory.CreateUserWithPasswordAsync("alice", OldPassword);
        HttpClient client = CreateSignedOutClient();
        Dictionary<string, string> resetForm = await OpenResetFormFromEmailAsync(client, user.Email!);
        await SubmitResetFormAsync(client, resetForm);

        // Act: the same form (same token) again.
        HttpResponseMessage response = await SubmitResetFormAsync(client, resetForm);
        string html = await response.Content.ReadAsStringAsync();

        // Assert: the form comes back with the friendly message instead of a redirect.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(InvalidLinkMessage, html);
    }

    [Fact]
    public async Task ResetPassword_GarbledCode_ReturnsBadRequest()
    {
        // Arrange: "!!!" isn't valid Base64Url, like a link that was cut short or edited.
        HttpClient client = CreateSignedOutClient();

        // Act
        HttpResponseMessage response = await client.GetAsync("/Account/ResetPassword?email=someone@example.com&code=!!!");

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private HttpClient CreateSignedOutClient() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    // Does what the user does: asks for a reset, opens the link in the email, and reads the hidden Email and
    // Code fields the page puts in its form. Returns the form, already filled in with NewPassword.
    private async Task<Dictionary<string, string>> OpenResetFormFromEmailAsync(HttpClient client, string email)
    {
        HttpResponseMessage forgot = await client.PostFormSignedOutAsync("/Account/ForgotPassword",
            new() { ["Email"] = email });
        Assert.StartsWith("/Account/CheckEmail", forgot.Headers.Location?.OriginalString);

        SentEmail sent = Assert.Single(factory.Emails.SentTo(email));
        string page = await client.GetStringAsync(sent.LinkPathAndQuery());

        return new Dictionary<string, string>
        {
            ["Email"] = HiddenFieldValue(page, "Email"),
            ["Code"] = HiddenFieldValue(page, "Code"),
            ["Password"] = NewPassword,
            ["ConfirmPassword"] = NewPassword
        };
    }

    // A copy each time, because PostFormSignedOutAsync adds the antiforgery token to the dictionary it gets.
    private static Task<HttpResponseMessage> SubmitResetFormAsync(HttpClient client, Dictionary<string, string> form) =>
        client.PostFormSignedOutAsync("/Account/ResetPassword", new Dictionary<string, string>(form));

    // Reads <input ... name="Code" value="..."> from the page. The value is HTML-encoded (a token's "+"
    // comes out as "&#x2B;"), so decode it the way a browser does before sending it back.
    private static string HiddenFieldValue(string html, string name)
    {
        Match match = InputValueRegex().Matches(html).FirstOrDefault(m => m.Groups["name"].Value == name)
            ?? throw new InvalidOperationException($"No input named {name} on the page.");
        return System.Net.WebUtility.HtmlDecode(match.Groups["value"].Value);
    }

    [GeneratedRegex(@"name=""(?<name>[^""]+)"" value=""(?<value>[^""]*)""")]
    private static partial Regex InputValueRegex();
}
