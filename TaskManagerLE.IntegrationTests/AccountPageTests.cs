using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TaskManagerLE.IntegrationTests;

// Account pages that should, or shouldn't, be reachable.
public class AccountPageTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    [Fact]
    public async Task CheckEmail_EmailInQueryString_ReturnsOk()
    {
        // Arrange
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        // Act
        HttpResponseMessage response = await client.GetAsync("/Account/CheckEmail?email=someone@example.com");

        // Assert: the page shows, instead of a 500 from looking for a view named after the email.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    // The app has its own account pages (AccountController). Identity's ready-made ones at
    // /Identity/Account/... skip this app's rules, e.g. DeletePersonalData deletes the user's projects.
    [Theory]
    [InlineData("/Identity/Account/Register")]
    [InlineData("/Identity/Account/Manage/Email")]
    [InlineData("/Identity/Account/Manage/DeletePersonalData")]
    public async Task IdentityDefaultPage_SignedInUser_ReturnsNotFound(string path)
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        HttpClient alice = factory.CreateClientFor(aliceId);

        // Act
        HttpResponseMessage response = await alice.GetAsync(path);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
