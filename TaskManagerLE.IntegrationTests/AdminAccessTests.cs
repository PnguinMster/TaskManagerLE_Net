using System.Net;
using TaskManagerLE.Authorization;

namespace TaskManagerLE.IntegrationTests;

// What the Admin role can reach that a regular user can't. The matching "regular user gets 404" tests are
// in ProjectOwnershipTests and TaskOwnershipTests; together they show the role is what makes the difference.
// All tests in this class share one app and database, so each test creates its own users and projects.
public class AdminAccessTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    [Fact]
    public async Task Detail_AdminOpensOtherUsersProject_ReturnsOk()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        string adminId = await factory.CreateUserAsync("admin");
        int aliceProjectId = await factory.CreateProjectAsync(aliceId);
        HttpClient admin = factory.CreateClientFor(adminId, Roles.Admin);

        // Act
        HttpResponseMessage response = await admin.GetAsync($"/Project/Detail?projectId={aliceProjectId}");

        // Assert: same request as ProjectOwnershipTests.Detail_OtherUsersProject_ReturnsNotFound,
        // only the role differs, so this proves ProjectOwnerHandler lets admins through.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Index_AdminTaskList_IncludesOtherUsersTasks()
    {
        // Arrange: a unique name, so the assert can't be fooled by a task another test in this class made.
        string aliceId = await factory.CreateUserAsync("alice");
        string adminId = await factory.CreateUserAsync("admin");
        int aliceProjectId = await factory.CreateProjectAsync(aliceId);
        string taskName = $"Alice task {Guid.NewGuid():N}";
        await factory.CreateTaskAsync(aliceProjectId, taskName);
        HttpClient admin = factory.CreateClientFor(adminId, Roles.Admin);

        // Act
        HttpResponseMessage response = await admin.GetAsync("/Task");
        string html = await response.Content.ReadAsStringAsync();

        // Assert: the page renders every task the server sent, so Alice's task name being in the HTML
        // means TaskService.GetTaskListAsync included it for the admin.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(taskName, html);
    }
}
