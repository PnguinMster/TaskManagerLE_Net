using System.Net;

namespace TaskManagerLE.IntegrationTests;

// The whole request path for ownership: routing, login, controller, ProjectOwnerHandler and the database.
// All tests in this class share one app and database, so each test creates its own users and projects.
public class ProjectOwnershipTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    [Fact]
    public async Task Detail_OwnerRequestsOwnProject_ReturnsOk()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(aliceId);
        HttpClient alice = factory.CreateClientFor(aliceId);

        // Act
        HttpResponseMessage response = await alice.GetAsync($"/Project/Detail?projectId={projectId}");

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Detail_OtherUsersProject_ReturnsNotFound()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        string bobId = await factory.CreateUserAsync("bob");
        int aliceProjectId = await factory.CreateProjectAsync(aliceId);
        HttpClient bob = factory.CreateClientFor(bobId);

        // Act
        HttpResponseMessage response = await bob.GetAsync($"/Project/Detail?projectId={aliceProjectId}");

        // Assert: not found, not forbidden, so Bob can't even tell the project exists.
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Delete_OwnProject_RedirectsAndMovesProjectToTrash()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(aliceId);
        HttpClient alice = factory.CreateClientFor(aliceId);

        // Act
        HttpResponseMessage response = await alice.PostFormAsync("/Project/Delete",
            new() { ["projectId"] = projectId.ToString() });

        // Assert: also proves the antiforgery helper works (a missing token gives 400 Bad Request).
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True((await factory.FindProjectAsync(projectId)).IsDeleted);
    }

    [Fact]
    public async Task Delete_OtherUsersProject_ReturnsNotFoundAndProjectIsUnchanged()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        string bobId = await factory.CreateUserAsync("bob");
        int aliceProjectId = await factory.CreateProjectAsync(aliceId);
        HttpClient bob = factory.CreateClientFor(bobId);

        // Act
        HttpResponseMessage response = await bob.PostFormAsync("/Project/Delete",
            new() { ["projectId"] = aliceProjectId.ToString() });

        // Assert: the status code alone isn't enough, so check the database too.
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.False((await factory.FindProjectAsync(aliceProjectId)).IsDeleted);
    }

    [Fact]
    public async Task Update_OtherUsersProject_ReturnsNotFoundAndProjectIsUnchanged()
    {
        // Arrange: a valid form, so a NotFound can only come from the ownership check, not validation.
        string aliceId = await factory.CreateUserAsync("alice");
        string bobId = await factory.CreateUserAsync("bob");
        int aliceProjectId = await factory.CreateProjectAsync(aliceId);
        HttpClient bob = factory.CreateClientFor(bobId);

        // Act
        HttpResponseMessage response = await bob.PostFormAsync("/Project/Update", new()
        {
            ["Id"] = aliceProjectId.ToString(),
            ["Name"] = "Renamed by Bob",
            ["DueDate"] = "2026-03-01",
        });

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Test project", (await factory.FindProjectAsync(aliceProjectId)).Name);
    }

    [Fact]
    public async Task Detail_DeletedProject_ReturnsNotFound()
    {
        // Arrange: Alice owns it, so only the soft-delete query filter can hide it.
        string aliceId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(aliceId);
        await factory.SoftDeleteProjectAsync(projectId, aliceId);
        HttpClient alice = factory.CreateClientFor(aliceId);

        // Act
        HttpResponseMessage response = await alice.GetAsync($"/Project/Detail?projectId={projectId}");

        // Assert: a project in the Trash is only reachable from the Trash page.
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    // Restore and Purge load with IgnoreQueryFilters, so the soft-delete filter doesn't protect them:
    // only the ownership check does.
    [Fact]
    public async Task Restore_ActiveProject_ReturnsNotFound()
    {
        // Arrange: the owner, so only the "must be in the trash first" rule can stop this.
        string aliceId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(aliceId);
        HttpClient alice = factory.CreateClientFor(aliceId);

        // Act
        HttpResponseMessage response = await alice.PostFormAsync("/Project/Restore",
            new() { ["projectId"] = projectId.ToString() });

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.False((await factory.FindProjectAsync(projectId)).IsDeleted);
    }

    [Fact]
    public async Task Restore_OwnDeletedProject_RedirectsAndRestoresProject()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(aliceId);
        await factory.SoftDeleteProjectAsync(projectId, aliceId);
        HttpClient alice = factory.CreateClientFor(aliceId);

        // Act
        HttpResponseMessage response = await alice.PostFormAsync("/Project/Restore",
            new() { ["projectId"] = projectId.ToString() });

        // Assert
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.False((await factory.FindProjectAsync(projectId)).IsDeleted);
    }

    [Fact]
    public async Task Restore_OtherUsersDeletedProject_ReturnsNotFoundAndProjectStaysDeleted()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        string bobId = await factory.CreateUserAsync("bob");
        int aliceProjectId = await factory.CreateProjectAsync(aliceId);
        await factory.SoftDeleteProjectAsync(aliceProjectId, aliceId);
        HttpClient bob = factory.CreateClientFor(bobId);

        // Act
        HttpResponseMessage response = await bob.PostFormAsync("/Project/Restore",
            new() { ["projectId"] = aliceProjectId.ToString() });

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True((await factory.FindProjectAsync(aliceProjectId)).IsDeleted);
    }

    [Fact]
    public async Task Purge_OwnDeletedProject_RedirectsAndRemovesProject()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(aliceId);
        await factory.SoftDeleteProjectAsync(projectId, aliceId);
        HttpClient alice = factory.CreateClientFor(aliceId);

        // Act
        HttpResponseMessage response = await alice.PostFormAsync("/Project/Purge",
            new() { ["projectId"] = projectId.ToString() });

        // Assert
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.False(await factory.ProjectExistsAsync(projectId));
    }

    [Fact]
    public async Task Purge_OtherUsersDeletedProject_ReturnsNotFoundAndProjectAndTasksStillExist()
    {
        // Arrange: a project purge also removes its tasks, so check those survive too.
        string aliceId = await factory.CreateUserAsync("alice");
        string bobId = await factory.CreateUserAsync("bob");
        int aliceProjectId = await factory.CreateProjectAsync(aliceId);
        int aliceTaskId = await factory.CreateTaskAsync(aliceProjectId);
        await factory.SoftDeleteProjectAsync(aliceProjectId, aliceId);
        HttpClient bob = factory.CreateClientFor(bobId);

        // Act
        HttpResponseMessage response = await bob.PostFormAsync("/Project/Purge",
            new() { ["projectId"] = aliceProjectId.ToString() });

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True(await factory.ProjectExistsAsync(aliceProjectId));
        Assert.True(await factory.TaskExistsAsync(aliceTaskId));
    }
}
