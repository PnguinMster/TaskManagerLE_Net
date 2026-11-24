using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using TaskManagerLE.Models;

namespace TaskManagerLE.IntegrationTests;

// The real login form (AccountController.Login), posted by a signed-out client.
// These tests check the response to the POST itself: a successful login's cookie wouldn't sign in later
// requests here, because TestAppFactory reads the user from TestAuthHandler instead of the cookie.
// All tests in this class share one app and database, so each test creates its own users.
public class LoginTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    private const string Password = "Correct1Pass";
    private const string LockedOutMessage = "Account locked. Try again later.";
    private const string InvalidLoginMessage = "Invalid username or password. Please try again.";

    // The cookie SignInManager sets; IdentityConstants.ApplicationScheme is "Identity.Application".
    private const string SignInCookie = ".AspNetCore.Identity.Application";

    // Identity's default MaxFailedAccessAttempts (Program.cs doesn't change it).
    private const int AttemptsBeforeLockout = 5;

    [Fact]
    public async Task Login_FiveWrongPasswords_LocksOutEvenWithCorrectPassword()
    {
        // Arrange
        ApplicationUser user = await factory.CreateUserWithPasswordAsync("alice", Password);
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        for (int attempt = 0; attempt < AttemptsBeforeLockout; attempt++)
            await LoginAsync(client, user.UserName!, "Wrong1Password");

        // Act: the right password, after the lockout.
        HttpResponseMessage response = await LoginAsync(client, user.UserName!, Password);
        string html = await response.Content.ReadAsStringAsync();

        // Assert: the form comes back (200) instead of a redirect home, with the lockout message.
        // Locking out the correct password too is the point: otherwise guessing could just continue.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(LockedOutMessage, html);
    }

    [Fact]
    public async Task Login_ByEmail_Succeeds()
    {
        // Arrange
        ApplicationUser user = await factory.CreateUserWithPasswordAsync("alice", Password);
        HttpClient client = CreateSignedOutClient();

        // Act: an "@" makes the controller look the user up by email instead of username.
        HttpResponseMessage response = await LoginAsync(client, user.Email!, Password);

        // Assert: home, with the sign-in cookie set.
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        Assert.True(SetsCookie(response, SignInCookie), "Expected the sign-in cookie to be set.");
    }

    [Fact]
    public async Task Login_WrongPassword_ShowsGenericError()
    {
        // Arrange
        ApplicationUser user = await factory.CreateUserWithPasswordAsync("alice", Password);
        HttpClient client = CreateSignedOutClient();

        // Act
        HttpResponseMessage response = await LoginAsync(client, user.UserName!, "Wrong1Password");
        string html = await response.Content.ReadAsStringAsync();

        // Assert: the same message an unknown username gets, so the form doesn't reveal which accounts exist.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(InvalidLoginMessage, html);
        Assert.False(SetsCookie(response, SignInCookie));
    }

    [Fact]
    public async Task Login_ExternalReturnUrl_RedirectsHome()
    {
        // Arrange
        ApplicationUser user = await factory.CreateUserWithPasswordAsync("alice", Password);
        HttpClient client = CreateSignedOutClient();

        // Act: a crafted login link that tries to send the user to another site afterwards (open redirect).
        HttpResponseMessage response = await LoginAsync(client, user.UserName!, Password,
            returnUrl: "https://evil.example");

        // Assert: signed in, but sent home instead.
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
    }

    private HttpClient CreateSignedOutClient() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string usernameOrEmail, string password,
        string? returnUrl = null)
    {
        Dictionary<string, string> fields = new()
        {
            ["UsernameOrEmail"] = usernameOrEmail,
            ["Password"] = password
        };
        if (returnUrl is not null)
            fields["ReturnUrl"] = returnUrl;

        return client.PostFormSignedOutAsync("/Account/Login", fields);
    }

    private static bool SetsCookie(HttpResponseMessage response, string cookieName) =>
        response.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? cookies)
        && cookies.Any(c => c.StartsWith($"{cookieName}="));
}
