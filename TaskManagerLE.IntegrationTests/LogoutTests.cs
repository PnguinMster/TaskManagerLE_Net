using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TaskManagerLE.IntegrationTests;

// AccountController.Logout checks the antiforgery token itself, and only while someone is signed in.
public class LogoutTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    [Fact]
    public async Task Logout_AlreadySignedOutNoToken_RedirectsNotBadRequest()
    {
        // Arrange: an old tab whose user already logged out somewhere else. Its token was issued to the
        // signed-in user, so it's useless now; posting none at all is the same situation.
        HttpClient client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        // Act: posted directly, without PostFormSignedOutAsync, so there's no token.
        HttpResponseMessage response = await client.PostAsync("/Account/Logout",
            new FormUrlEncodedContent(new Dictionary<string, string>()));

        // Assert: a normal trip home, not the 400 that [ValidateAntiForgeryToken] would have given.
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.OriginalString);
    }
}
