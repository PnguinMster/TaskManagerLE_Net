using System.Net;

namespace TaskManagerLE.IntegrationTests;

// UseStatusCodePagesWithReExecute (Program.cs) re-runs empty error responses through HomeController.Status,
// which picks the page to show. The status code itself must stay the real one.
public class ErrorPageTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    private const string PageNotFoundHeading = "Page not found";

    [Fact]
    public async Task UnknownUrl_Returns404PageNotFound()
    {
        // Arrange
        string userId = await factory.CreateUserAsync("alice");
        HttpClient client = factory.CreateClientFor(userId);

        // Act
        HttpResponseMessage response = await client.GetAsync("/does-not-exist");
        string html = await response.Content.ReadAsStringAsync();

        // Assert: still a 404 (not a 200 "friendly" page), and the page shows the path the user tried.
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains(PageNotFoundHeading, html);
        Assert.Contains("/does-not-exist", html);
    }

    [Fact]
    public async Task StatusDirect_Code200_Treated404()
    {
        // Arrange
        HttpClient client = factory.CreateClient();

        // Act: someone opens the error page's own URL with a code that isn't an error.
        HttpResponseMessage response = await client.GetAsync("/Home/Status?code=200");
        string html = await response.Content.ReadAsStringAsync();

        // Assert: there's no error to show, so it's treated as a missing page rather than "Error 200".
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains(PageNotFoundHeading, html);
    }
}
