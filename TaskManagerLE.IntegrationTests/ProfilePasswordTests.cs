using System.Net;
using TaskManagerLE.Models;

namespace TaskManagerLE.IntegrationTests;

// The "Change password" card on the Profile page (ProfileController.ChangePassword).
// All tests in this class share one app and database, so each test creates its own users.
public class ProfilePasswordTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    private const string WrongCurrentMessage = "The current password is incorrect.";

    [Fact]
    public async Task ChangePassword_Valid_ChangesPasswordAndRedirectsToProfile()
    {
        // Arrange
        ApplicationUser alice = await factory.CreateUserWithPasswordAsync("alice", TestData.OldPassword);
        HttpClient client = factory.CreateClientFor(alice.Id);

        // Act
        HttpResponseMessage response = await SubmitChangePasswordAsync(client, currentPassword: TestData.OldPassword);

        // Assert: back to Profile, and Identity now accepts only the new password.
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith("/Profile", response.Headers.Location?.OriginalString);
        Assert.True(await factory.CheckPasswordAsync(alice.Id, TestData.NewPassword));
        Assert.False(await factory.CheckPasswordAsync(alice.Id, TestData.OldPassword));
    }

    [Fact]
    public async Task ChangePassword_WrongCurrent_ShowsErrorAndKeepsOldPassword()
    {
        // Arrange
        ApplicationUser alice = await factory.CreateUserWithPasswordAsync("alice", TestData.OldPassword);
        HttpClient client = factory.CreateClientFor(alice.Id);

        // Act
        HttpResponseMessage response = await SubmitChangePasswordAsync(client, currentPassword: TestData.WrongPassword);
        string html = await response.Content.ReadAsStringAsync();

        // Assert: the page comes back with the error instead of a redirect, and nothing changed.
        // Asking for the current password means someone at an unlocked computer can't take over the account.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(WrongCurrentMessage, html);
        Assert.True(await factory.CheckPasswordAsync(alice.Id, TestData.OldPassword));
        Assert.False(await factory.CheckPasswordAsync(alice.Id, TestData.NewPassword));
    }

    // The card's fields are nested in ProfileViewModel on the page, so their names carry the
    // "ChangePassword." prefix (the controller reads them with [Bind(Prefix = ...)]).
    private static Task<HttpResponseMessage> SubmitChangePasswordAsync(HttpClient client, string currentPassword) =>
        client.PostFormAsync("/Profile/ChangePassword", new()
        {
            ["ChangePassword.CurrentPassword"] = currentPassword,
            ["ChangePassword.NewPassword"] = TestData.NewPassword,
            ["ChangePassword.ConfirmNewPassword"] = TestData.NewPassword
        });
}
