using System.Net;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskManagerLE.Data;
using TaskManagerLE.Models;

namespace TaskManagerLE.IntegrationTests;

// The create modals post with fetch (submitModalForm in site.js) and read the response instead of
// following a redirect: 200 means "saved, reload the page"; 400 with ValidationProblemDetails JSON
// ({ "errors": { "Name": ["..."] } }) means "keep the modal open and show these errors under each field".
// These tests pin that contract, so a change on the server can't silently break the modals.
public class CreateEndpointTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    // A spaces-only name instead of "": the client-side check already blocks both, but "   " is the
    // harder case for the server, since a plain "is it empty?" check would let it through.
    private const string BlankName = "   ";

    [Fact]
    public async Task Create_ProjectWithEmptyName_ReturnsValidationProblemWithNameError()
    {
        // Arrange
        string userId = await factory.CreateUserAsync("alice");
        HttpClient client = factory.CreateClientFor(userId);

        // Act
        HttpResponseMessage response = await client.PostFormAsync("/Project/Create", ProjectForm(BlankName));

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertHasNameErrorAsync(response);
    }

    [Fact]
    public async Task Create_ProjectNameOverMaxLength_ReturnsBadRequest()
    {
        // Arrange: one character over the limit the modal's counter shows (n/70).
        string userId = await factory.CreateUserAsync("alice");
        HttpClient client = factory.CreateClientFor(userId);
        string tooLong = new('a', ItemConstraints.NameMaxLength + 1);

        // Act
        HttpResponseMessage response = await client.PostFormAsync("/Project/Create", ProjectForm(tooLong));

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertHasNameErrorAsync(response);
    }

    [Fact]
    public async Task Create_ValidProject_ReturnsOkAndSavesWithCurrentUserAsOwner()
    {
        // Arrange: a unique name, so the lookup can't find another test's project in the shared database.
        string userId = await factory.CreateUserAsync("alice");
        HttpClient client = factory.CreateClientFor(userId);
        string name = $"Project {Guid.NewGuid():N}";

        // Act
        HttpResponseMessage response = await client.PostFormAsync("/Project/Create", ProjectForm(name));

        // Assert: the owner comes from the signed-in user, not from anything in the form.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        ProjectItem saved = await FindProjectByNameAsync(name);
        Assert.Equal(userId, saved.OwnerId);
    }

    // Task Create checks ownership of the project before validating, so the task tests below use the
    // user's own project. With someone else's project they'd get 404 and never reach validation.
    [Fact]
    public async Task Create_TaskWithEmptyName_ReturnsValidationProblemWithNameError()
    {
        // Arrange
        string userId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(userId);
        HttpClient client = factory.CreateClientFor(userId);

        // Act
        HttpResponseMessage response = await client.PostFormAsync("/Task/Create", TaskForm(projectId, BlankName));

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertHasNameErrorAsync(response);
    }

    [Fact]
    public async Task Create_TaskNameOverMaxLength_ReturnsBadRequest()
    {
        // Arrange
        string userId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(userId);
        HttpClient client = factory.CreateClientFor(userId);
        string tooLong = new('a', ItemConstraints.NameMaxLength + 1);

        // Act
        HttpResponseMessage response = await client.PostFormAsync("/Task/Create", TaskForm(projectId, tooLong));

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await AssertHasNameErrorAsync(response);
    }

    [Fact]
    public async Task Create_ValidTask_ReturnsOkAndSavesInProject()
    {
        // Arrange
        string userId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(userId);
        HttpClient client = factory.CreateClientFor(userId);
        string name = $"Task {Guid.NewGuid():N}";

        // Act
        HttpResponseMessage response = await client.PostFormAsync("/Task/Create", TaskForm(projectId, name));

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        TaskItem saved = await FindTaskByNameAsync(name);
        Assert.Equal(projectId, saved.ProjectId);
    }

    // site.js looks up errors by field name, so check the exact shape: errors.Name is a non-empty array.
    // The key stays "Name" (not "name"): the JSON serializer camel-cases properties, not dictionary keys.
    private static async Task AssertHasNameErrorAsync(HttpResponseMessage response)
    {
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);

        using JsonDocument json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(json.RootElement.GetProperty("errors").TryGetProperty("Name", out JsonElement nameErrors),
            "Expected errors.Name in the response.");
        Assert.NotEmpty(nameErrors.EnumerateArray());
    }

    // The fields the create view models need to pass validation. Status and Priority are left out,
    // so they bind to their defaults.
    private static Dictionary<string, string> ProjectForm(string name) => new()
    {
        ["Name"] = name,
        ["DueDate"] = "2026-03-01",
    };

    private static Dictionary<string, string> TaskForm(int projectId, string name) => new()
    {
        ["ProjectId"] = projectId.ToString(),
        ["Name"] = name,
        ["DueDate"] = "2026-03-01",
    };

    // Looked up by name because Create returns no id. Same scoped-context approach as TestData.
    private async Task<ProjectItem> FindProjectByNameAsync(string name)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await context.ProjectItems.AsNoTracking().SingleAsync(p => p.Name == name);
    }

    private async Task<TaskItem> FindTaskByNameAsync(string name)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await context.TaskItems.AsNoTracking().SingleAsync(t => t.Name == name);
    }
}
