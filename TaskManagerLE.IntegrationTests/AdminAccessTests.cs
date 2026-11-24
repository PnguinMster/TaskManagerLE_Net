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
}
