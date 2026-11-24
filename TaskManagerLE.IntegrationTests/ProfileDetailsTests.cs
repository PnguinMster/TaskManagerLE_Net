using System.Net;
using TaskManagerLE.Models;

namespace TaskManagerLE.IntegrationTests;

// The account details card on Profile (ProfileController.Index POST). Email changes are in ProfileEmailTests,
// and the password card is in ProfilePasswordTests.
public class ProfileDetailsTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    private const string Password = "Correct1Pass";
    private const string WrongPasswordMessage = "The current password is incorrect.";

    [Fact]
    public async Task Index_WrongCurrentPassword_ShowsError()
    {
        // Arrange: a rename that would be valid, so only the password can stop it.
        ApplicationUser alice = await factory.CreateUserWithPasswordAsync("alice", Password);
        HttpClient client = factory.CreateClientFor(alice.Id);
        string newUserName = $"renamed_{Guid.NewGuid().ToString("N")[..12]}";

        // Act
        HttpResponseMessage response = await client.PostFormAsync("/Profile", new()
        {
            ["NewUserName"] = newUserName,
            ["NewEmail"] = alice.Email!,
            ["CurrentPassword"] = "Wrong1Password"
        });
        string html = await response.Content.ReadAsStringAsync();

        // Assert: the form comes back with the error, and the username wasn't changed.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(WrongPasswordMessage, html);
        Assert.Equal(alice.UserName, (await factory.FindUserAsync(alice.Id)).UserName);
    }
}
