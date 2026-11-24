using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using TaskManagerLE.Authorization;
using TaskManagerLE.Models;

namespace TaskManagerLE.IntegrationTests;

// The real register form (AccountController.Register), posted by a signed-out client.
// Like LoginTests, these check the POST's own response: the sign-in cookie it sets wouldn't sign in
// later requests here, because TestAppFactory reads the user from TestAuthHandler instead.
// All tests in this class share one app and database, so each test uses its own unique names.
public class RegisterTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    private const string Password = "Correct1Pass";

    // The cookie SignInManager sets; IdentityConstants.ApplicationScheme is "Identity.Application".
    private const string SignInCookie = ".AspNetCore.Identity.Application";

    [Fact]
    public async Task Register_Valid_RedirectsHomeSetsCookieAndAddsUserRole()
    {
        // Arrange
        HttpClient client = CreateSignedOutClient();
        string userName = NewUniqueUserName();

        // Act
        HttpResponseMessage response = await RegisterAsync(client, userName, $"{userName}@example.com");

        // Assert: home, signed in (the cookie), and in the User role, which the [Authorize] pages need.
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
        Assert.True(SetsCookie(response, SignInCookie), "Expected the sign-in cookie to be set.");

        using IServiceScope scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        ApplicationUser user = await userManager.FindByNameAsync(userName)
            ?? throw new InvalidOperationException($"User {userName} was not created.");
        Assert.True(await userManager.IsInRoleAsync(user, Roles.User));
    }

    [Fact]
    public async Task Register_TakenUserName_ReturnsFormWithError()
    {
        // Arrange: someone already has this username.
        ApplicationUser existing = await factory.CreateUserWithPasswordAsync("taken", Password);
        HttpClient client = CreateSignedOutClient();
        string newEmail = $"new_{Guid.NewGuid():N}@example.com";

        // Act: a different email, so the only problem is the username.
        HttpResponseMessage response = await RegisterAsync(client, existing.UserName!, newEmail);
        string html = await response.Content.ReadAsStringAsync();

        // Assert: the form comes back (200, not a redirect) with Identity's DuplicateUserName message
        // ("Username '...' is already taken."), and no second account was created.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("is already taken", html);
        Assert.False(SetsCookie(response, SignInCookie));

        using IServiceScope scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        Assert.Null(await userManager.FindByEmailAsync(newEmail));
    }

    [Fact]
    public async Task Register_NamePaddedWithSpaces_SavesTrimmedName()
    {
        // Arrange
        HttpClient client = CreateSignedOutClient();
        string userName = NewUniqueUserName();
        string email = $"{userName}@example.com";

        // Act: spaces around both values, like a pasted name.
        HttpResponseMessage response = await RegisterAsync(client, $"  {userName}  ", $"  {email}  ");

        // Assert: saved without the spaces, so logging in with the plain name works.
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);

        using IServiceScope scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        ApplicationUser user = await userManager.FindByEmailAsync(email)
            ?? throw new InvalidOperationException($"No user with email {email}.");
        Assert.Equal(userName, user.UserName);
        Assert.Equal(email, user.Email);
    }

    private HttpClient CreateSignedOutClient() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    // 12 hex characters keep it unique and well within the 30-character username limit, spaces included.
    private static string NewUniqueUserName() => $"reg_{Guid.NewGuid().ToString("N")[..12]}";

    private static Task<HttpResponseMessage> RegisterAsync(HttpClient client, string userName, string email) =>
        client.PostFormSignedOutAsync("/Account/Register", new()
        {
            ["UserName"] = userName,
            ["Email"] = email,
            ["Password"] = Password,
            ["ConfirmPassword"] = Password
        });

    private static bool SetsCookie(HttpResponseMessage response, string cookieName) =>
        response.Headers.TryGetValues("Set-Cookie", out IEnumerable<string>? cookies)
        && cookies.Any(c => c.StartsWith($"{cookieName}="));
}
