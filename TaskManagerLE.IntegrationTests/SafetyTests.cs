using System.Net;

namespace TaskManagerLE.IntegrationTests;

// Server-side backstops for things the UI already prevents: open redirects, forged posts, and an
// Empty Trash that wasn't confirmed. All tests share one app and database, so each creates its own data.
public class SafetyTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    [Fact]
    public async Task Delete_ExternalReturnUrl_RedirectsToLocalFallback()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(aliceId);
        int taskId = await factory.CreateTaskAsync(projectId);
        HttpClient alice = factory.CreateClientFor(aliceId);

        // Act: a crafted link tries to send the user to another site after the delete (open redirect).
        HttpResponseMessage response = await alice.PostFormAsync("/Task/Delete",
            new() { ["taskId"] = taskId.ToString(), ["returnUrl"] = "https://evil.example" });

        // Assert: the external URL is ignored and the user goes to the Tasks page instead.
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Task", response.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Post_WithoutAntiforgeryToken_ReturnsBadRequest()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(aliceId);
        int taskId = await factory.CreateTaskAsync(projectId);
        HttpClient alice = factory.CreateClientFor(aliceId);

        // Act: posted directly, without PostFormAsync, so there's no token. This is what a form
        // on another site would send (CSRF): the user is signed in, but the token is missing.
        HttpResponseMessage response = await alice.PostAsync("/Task/Delete",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["taskId"] = taskId.ToString() }));

        // Assert: [ValidateAntiForgeryToken] stops it before the action runs.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.False((await factory.FindTaskAsync(taskId)).IsDeleted);
    }

    [Fact]
    public async Task EmptyTrash_NotConfirmed_ReturnsBadRequest()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(aliceId);
        int taskId = await factory.CreateTaskAsync(projectId);
        await factory.SoftDeleteTaskAsync(taskId, aliceId);
        HttpClient alice = factory.CreateClientFor(aliceId);

        // Act: the box in the dialog wasn't ticked (e.g. the disabled button was re-enabled in dev tools).
        HttpResponseMessage response = await alice.PostFormAsync("/Trash/EmptyTrash",
            new() { ["confirmed"] = "false" });

        // Assert: nothing was permanently deleted.
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.True(await factory.TaskExistsAsync(taskId));
    }
}
