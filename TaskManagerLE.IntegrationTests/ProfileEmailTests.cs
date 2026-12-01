using System.Net;
using Microsoft.AspNetCore.WebUtilities;
using TaskManagerLE.Models;

namespace TaskManagerLE.IntegrationTests;

// Changing your email on the Profile page: the email only changes once the link sent to the new
// address is opened (ProfileController.ConfirmEmailChange). Emails are caught by FakeEmailSender.
// All tests in this class share one app and database, so each test creates its own users.
public class ProfileEmailTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    private const string EmailInUseMessage = "That email address is already in use.";

    [Fact]
    public async Task Index_NewEmail_SendsLinkAndEmailUnchangedUntilConfirmed()
    {
        // Arrange
        ApplicationUser alice = await factory.CreateUserWithPasswordAsync("alice", TestData.Password);
        HttpClient client = factory.CreateClientFor(alice.Id);
        string newEmail = NewUniqueEmail();

        // Act
        HttpResponseMessage response = await SubmitDetailsAsync(client, alice.UserName!, newEmail);

        // Assert: one link goes to the new address, and the saved email is still the old one.
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        SentEmail sent = Assert.Single(factory.Emails.SentTo(newEmail));
        Assert.StartsWith("/Profile/ConfirmEmailChange?", sent.LinkPathAndQuery());
        Assert.Equal(alice.Email, (await factory.FindUserAsync(alice.Id)).Email);
    }

    [Fact]
    public async Task ConfirmEmailChange_ValidLink_ChangesEmail()
    {
        // Arrange
        ApplicationUser alice = await factory.CreateUserWithPasswordAsync("alice", TestData.Password);
        HttpClient client = factory.CreateClientFor(alice.Id);
        string newEmail = NewUniqueEmail();
        await SubmitDetailsAsync(client, alice.UserName!, newEmail);
        string link = Assert.Single(factory.Emails.SentTo(newEmail)).LinkPathAndQuery();

        // Act
        HttpResponseMessage response = await client.GetAsync(link);

        // Assert
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(newEmail, (await factory.FindUserAsync(alice.Id)).Email);
    }

    // The token in the link is tied to the address it was sent for. Editing the email in the link
    // (e.g. to an address someone else controls) must not change the account's email.
    [Fact]
    public async Task ConfirmEmailChange_EmailEditedInLink_LeavesEmailUnchanged()
    {
        // Arrange
        ApplicationUser alice = await factory.CreateUserWithPasswordAsync("alice", TestData.Password);
        HttpClient client = factory.CreateClientFor(alice.Id);
        string newEmail = NewUniqueEmail();
        string otherEmail = NewUniqueEmail();
        await SubmitDetailsAsync(client, alice.UserName!, newEmail);
        string link = Assert.Single(factory.Emails.SentTo(newEmail)).LinkPathAndQuery();
        string editedLink = WithQueryValue(link, "email", otherEmail);

        // Act
        HttpResponseMessage response = await client.GetAsync(editedLink);

        // Assert: back to Profile (with an error toast), and the email is still the original.
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(alice.Email, (await factory.FindUserAsync(alice.Id)).Email);
    }

    [Fact]
    public async Task Index_EmailTakenByOtherUser_ShowsErrorAndUsernameUnchanged()
    {
        // Arrange: Alice tries to take Bob's email and rename herself in the same save.
        ApplicationUser alice = await factory.CreateUserWithPasswordAsync("alice", TestData.Password);
        ApplicationUser bob = await factory.CreateUserWithPasswordAsync("bob", TestData.Password);
        HttpClient client = factory.CreateClientFor(alice.Id);
        string newUserName = $"renamed_{Guid.NewGuid().ToString("N")[..12]}";

        // Act
        HttpResponseMessage response = await SubmitDetailsAsync(client, newUserName, bob.Email!);
        string html = await response.Content.ReadAsStringAsync();

        // Assert: the form comes back with the error, and nothing was saved: the email check runs
        // before the username change, so a rejected email doesn't leave the new username half-saved.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(EmailInUseMessage, html);
        ApplicationUser saved = await factory.FindUserAsync(alice.Id);
        Assert.Equal(alice.UserName, saved.UserName);
        Assert.Equal(alice.Email, saved.Email);
        Assert.Empty(factory.Emails.SentTo(bob.Email!));
    }

    // Rebuilds a path-and-query link with one value swapped. Parsing the query (rather than a text replace)
    // doesn't depend on exactly how the app encoded the value, e.g. whether "@" became "%40".
    private static string WithQueryValue(string pathAndQuery, string key, string value)
    {
        string[] parts = pathAndQuery.Split('?', 2);
        Dictionary<string, string?> query = QueryHelpers.ParseQuery(parts[1])
            .ToDictionary(pair => pair.Key, pair => (string?)pair.Value.ToString());
        Assert.True(query.ContainsKey(key), $"The link has no {key} value.");

        query[key] = value;
        return QueryHelpers.AddQueryString(parts[0], query);
    }

    private static string NewUniqueEmail() => $"new_{Guid.NewGuid():N}@example.com";

    // The account details card on Profile/Index. It always posts all three fields.
    private static Task<HttpResponseMessage> SubmitDetailsAsync(HttpClient client, string userName, string email) =>
        client.PostFormAsync("/Profile", new()
        {
            ["NewUserName"] = userName,
            ["NewEmail"] = email,
            ["CurrentPassword"] = TestData.Password
        });
}
