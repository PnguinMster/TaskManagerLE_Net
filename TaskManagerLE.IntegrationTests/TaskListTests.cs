using System.Net;
using TaskManagerLE.Models.Enums;

namespace TaskManagerLE.IntegrationTests;

// What the Tasks page (/Task) lists for its own user. Who can see whose tasks is in
// TaskOwnershipTests and AdminAccessTests; this class is about the page's own rules.
// All tests in this class share one app and database, so each test creates its own users and data.
public class TaskListTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    [Fact]
    public async Task Index_ArchivedProjectTask_HiddenByDefault()
    {
        // Arrange: one task in an archived project, one in an active project.
        // Unique names, so the asserts can't match a task another test in this class made.
        string aliceId = await factory.CreateUserAsync("alice");
        int archivedProjectId = await factory.CreateProjectAsync(aliceId, ProjectStatus.Archived);
        int activeProjectId = await factory.CreateProjectAsync(aliceId, ProjectStatus.Active);
        string archivedTaskName = $"Archived task {Guid.NewGuid():N}";
        string activeTaskName = $"Active task {Guid.NewGuid():N}";
        await factory.CreateTaskAsync(archivedProjectId, archivedTaskName);
        await factory.CreateTaskAsync(activeProjectId, activeTaskName);
        HttpClient alice = factory.CreateClientFor(aliceId);

        // Act
        HttpResponseMessage response = await alice.GetAsync("/Task");
        string html = await response.Content.ReadAsStringAsync();

        // Assert: the active task shows, so the list rendered; only the archived one is left out.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(activeTaskName, html);
        Assert.DoesNotContain(archivedTaskName, html);
    }

    [Fact]
    public async Task Index_ShowArchived_IncludesArchivedProjectTask()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        int archivedProjectId = await factory.CreateProjectAsync(aliceId, ProjectStatus.Archived);
        string archivedTaskName = $"Archived task {Guid.NewGuid():N}";
        await factory.CreateTaskAsync(archivedProjectId, archivedTaskName);
        HttpClient alice = factory.CreateClientFor(aliceId);

        // Act: the "Include archived projects" option on the page sends this query string.
        HttpResponseMessage response = await alice.GetAsync("/Task?showArchived=true");
        string html = await response.Content.ReadAsStringAsync();

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(archivedTaskName, html);
    }
}
