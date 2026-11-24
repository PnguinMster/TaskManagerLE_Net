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

    private static Task<HttpResponseMessage> LoginAsync(HttpClient client, string usernameOrEmail, string password) =>
        client.PostFormSignedOutAsync("/Account/Login", new()
        {
            ["UsernameOrEmail"] = usernameOrEmail,
            ["Password"] = password
        });
}
