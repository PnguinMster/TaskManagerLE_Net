using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskManagerLE.Data;
using TaskStatus = TaskManagerLE.Models.Enums.TaskStatus;

namespace TaskManagerLE.IntegrationTests;

// Tasks have no owner of their own: TaskController authorizes them through their parent project.
// All tests in this class share one app and database, so each test creates its own users and data.
public class TaskOwnershipTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    // The regular-user side of AdminAccessTests.Index_AdminTaskList_IncludesOtherUsersTasks.
    [Fact]
    public async Task Index_OtherUsersTask_IsNotListed()
    {
        // Arrange: unique names, so the asserts can't match a task another test in this class made.
        string aliceId = await factory.CreateUserAsync("alice");
        string bobId = await factory.CreateUserAsync("bob");
        int aliceProjectId = await factory.CreateProjectAsync(aliceId);
        int bobProjectId = await factory.CreateProjectAsync(bobId);
        string aliceTaskName = $"Alice task {Guid.NewGuid():N}";
        string bobTaskName = $"Bob task {Guid.NewGuid():N}";
        await factory.CreateTaskAsync(aliceProjectId, aliceTaskName);
        await factory.CreateTaskAsync(bobProjectId, bobTaskName);
        HttpClient bob = factory.CreateClientFor(bobId);

        // Act
        HttpResponseMessage response = await bob.GetAsync("/Task");
        string html = await response.Content.ReadAsStringAsync();

        // Assert: Bob's own task is there, which shows the list really rendered; without that check,
        // an empty or broken page would also "not contain" Alice's task and pass.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains(bobTaskName, html);
        Assert.DoesNotContain(aliceTaskName, html);
    }

    [Fact]
    public async Task Delete_OwnTask_RedirectsAndMovesTaskToTrash()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(aliceId);
        int taskId = await factory.CreateTaskAsync(projectId);
        HttpClient alice = factory.CreateClientFor(aliceId);

        // Act
        HttpResponseMessage response = await alice.PostFormAsync("/Task/Delete",
            new() { ["taskId"] = taskId.ToString() });

        // Assert
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.True((await factory.FindTaskAsync(taskId)).IsDeleted);
    }

    [Fact]
    public async Task Delete_TaskInOtherUsersProject_ReturnsNotFoundAndTaskIsUnchanged()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        string bobId = await factory.CreateUserAsync("bob");
        int aliceProjectId = await factory.CreateProjectAsync(aliceId);
        int aliceTaskId = await factory.CreateTaskAsync(aliceProjectId);
        HttpClient bob = factory.CreateClientFor(bobId);

        // Act
        HttpResponseMessage response = await bob.PostFormAsync("/Task/Delete",
            new() { ["taskId"] = aliceTaskId.ToString() });

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.False((await factory.FindTaskAsync(aliceTaskId)).IsDeleted);
    }

    [Fact]
    public async Task Update_MoveOwnTaskToOwnOtherProject_ReturnsOkAndMovesTask()
    {
        // Arrange
        string bobId = await factory.CreateUserAsync("bob");
        int bobFirstProjectId = await factory.CreateProjectAsync(bobId);
        int bobSecondProjectId = await factory.CreateProjectAsync(bobId);
        int bobTaskId = await factory.CreateTaskAsync(bobFirstProjectId);
        HttpClient bob = factory.CreateClientFor(bobId);

        // Act
        HttpResponseMessage response = await bob.PostFormAsync("/Task/Update",
            UpdateForm(bobTaskId, bobSecondProjectId));

        // Assert: proves the form is valid, so the NotFound in the next test comes from the ownership check.
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(bobSecondProjectId, (await factory.FindTaskAsync(bobTaskId)).ProjectId);
    }

    [Fact]
    public async Task Update_MoveOwnTaskToOtherUsersProject_ReturnsNotFoundAndTaskStaysPut()
    {
        // Arrange: Bob owns the task, so the first check passes. Only the target project check can stop him.
        string aliceId = await factory.CreateUserAsync("alice");
        string bobId = await factory.CreateUserAsync("bob");
        int aliceProjectId = await factory.CreateProjectAsync(aliceId);
        int bobProjectId = await factory.CreateProjectAsync(bobId);
        int bobTaskId = await factory.CreateTaskAsync(bobProjectId);
        HttpClient bob = factory.CreateClientFor(bobId);

        // Act
        HttpResponseMessage response = await bob.PostFormAsync("/Task/Update",
            UpdateForm(bobTaskId, aliceProjectId));

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(bobProjectId, (await factory.FindTaskAsync(bobTaskId)).ProjectId);
    }

    [Fact]
    public async Task Create_TaskInOtherUsersProject_ReturnsNotFoundAndNoTaskAdded()
    {
        // Arrange: a unique name, so the check below can't find a task another test made.
        string aliceId = await factory.CreateUserAsync("alice");
        string bobId = await factory.CreateUserAsync("bob");
        int aliceProjectId = await factory.CreateProjectAsync(aliceId);
        string taskName = $"Bob's task {Guid.NewGuid():N}";
        HttpClient bob = factory.CreateClientFor(bobId);

        // Act
        HttpResponseMessage response = await bob.PostFormAsync("/Task/Create", new()
        {
            ["ProjectId"] = aliceProjectId.ToString(),
            ["Name"] = taskName,
            ["DueDate"] = "2026-03-01",
        });

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.False(await TaskNamedExistsAsync(taskName));
    }

    [Fact]
    public async Task Update_TaskInOtherUsersProject_ReturnsNotFoundAndTaskIsUnchanged()
    {
        // Arrange: the same ProjectId as the task already has, so this is an edit in place, not a move.
        // Only the first ownership check (on the task itself) can stop Bob.
        string aliceId = await factory.CreateUserAsync("alice");
        string bobId = await factory.CreateUserAsync("bob");
        int aliceProjectId = await factory.CreateProjectAsync(aliceId);
        int aliceTaskId = await factory.CreateTaskAsync(aliceProjectId);
        HttpClient bob = factory.CreateClientFor(bobId);

        // Act
        HttpResponseMessage response = await bob.PostFormAsync("/Task/Update",
            UpdateForm(aliceTaskId, aliceProjectId));

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("Test task", (await factory.FindTaskAsync(aliceTaskId)).Name);
    }

    [Fact]
    public async Task ToggleCompletion_TaskInOtherUsersProject_ReturnsNotFound()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        string bobId = await factory.CreateUserAsync("bob");
        int aliceProjectId = await factory.CreateProjectAsync(aliceId);
        int aliceTaskId = await factory.CreateTaskAsync(aliceProjectId);
        HttpClient bob = factory.CreateClientFor(bobId);

        // Act
        HttpResponseMessage response = await bob.PostFormAsync("/Task/ToggleCompletion",
            new() { ["taskId"] = aliceTaskId.ToString() });

        // Assert: still the ToDo a new task starts with, not Done.
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(TaskStatus.ToDo, (await factory.FindTaskAsync(aliceTaskId)).Status);
    }

    [Fact]
    public async Task UndoCompletion_TaskInOtherUsersProject_ReturnsNotFound()
    {
        // Arrange: Done, so the "only undo if still done" rule would let the change through;
        // only the ownership check can stop it.
        string aliceId = await factory.CreateUserAsync("alice");
        string bobId = await factory.CreateUserAsync("bob");
        int aliceProjectId = await factory.CreateProjectAsync(aliceId);
        int aliceTaskId = await factory.CreateTaskAsync(aliceProjectId);
        await factory.SetTaskStatusAsync(aliceTaskId, TaskStatus.Done);
        HttpClient bob = factory.CreateClientFor(bobId);

        // Act
        HttpResponseMessage response = await bob.PostFormAsync("/Task/UndoCompletion", new()
        {
            ["taskId"] = aliceTaskId.ToString(),
            ["previousStatus"] = ((int)TaskStatus.InProgress).ToString(),
        });

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(TaskStatus.Done, (await factory.FindTaskAsync(aliceTaskId)).Status);
    }

    // Restore and Purge load with IgnoreQueryFilters, so the soft-delete filter doesn't protect them:
    // only the ownership check does.
    [Fact]
    public async Task Restore_OwnDeletedTask_RedirectsAndRestoresTask()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(aliceId);
        int taskId = await factory.CreateTaskAsync(projectId);
        await factory.SoftDeleteTaskAsync(taskId, aliceId);
        HttpClient alice = factory.CreateClientFor(aliceId);

        // Act
        HttpResponseMessage response = await alice.PostFormAsync("/Task/Restore",
            new() { ["taskId"] = taskId.ToString() });

        // Assert
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.False((await factory.FindTaskAsync(taskId)).IsDeleted);
    }

    [Fact]
    public async Task Restore_DeletedTaskInOtherUsersProject_ReturnsNotFoundAndTaskStaysDeleted()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        string bobId = await factory.CreateUserAsync("bob");
        int aliceProjectId = await factory.CreateProjectAsync(aliceId);
        int aliceTaskId = await factory.CreateTaskAsync(aliceProjectId);
        await factory.SoftDeleteTaskAsync(aliceTaskId, aliceId);
        HttpClient bob = factory.CreateClientFor(bobId);

        // Act
        HttpResponseMessage response = await bob.PostFormAsync("/Task/Restore",
            new() { ["taskId"] = aliceTaskId.ToString() });

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True((await factory.FindTaskAsync(aliceTaskId)).IsDeleted);
    }

    [Fact]
    public async Task Purge_OwnDeletedTask_RedirectsAndRemovesTask()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(aliceId);
        int taskId = await factory.CreateTaskAsync(projectId);
        await factory.SoftDeleteTaskAsync(taskId, aliceId);
        HttpClient alice = factory.CreateClientFor(aliceId);

        // Act
        HttpResponseMessage response = await alice.PostFormAsync("/Task/Purge",
            new() { ["taskId"] = taskId.ToString() });

        // Assert
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.False(await factory.TaskExistsAsync(taskId));
    }

    [Fact]
    public async Task Purge_DeletedTaskInOtherUsersProject_ReturnsNotFoundAndTaskStillExists()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        string bobId = await factory.CreateUserAsync("bob");
        int aliceProjectId = await factory.CreateProjectAsync(aliceId);
        int aliceTaskId = await factory.CreateTaskAsync(aliceProjectId);
        await factory.SoftDeleteTaskAsync(aliceTaskId, aliceId);
        HttpClient bob = factory.CreateClientFor(bobId);

        // Act
        HttpResponseMessage response = await bob.PostFormAsync("/Task/Purge",
            new() { ["taskId"] = aliceTaskId.ToString() });

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True(await factory.TaskExistsAsync(aliceTaskId));
    }

    [Fact]
    public async Task Purge_ActiveTask_ReturnsNotFoundAndTaskStillExists()
    {
        // Arrange: the owner, so only the "must be in the trash first" rule can stop this.
        string aliceId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(aliceId);
        int taskId = await factory.CreateTaskAsync(projectId);
        HttpClient alice = factory.CreateClientFor(aliceId);

        // Act
        HttpResponseMessage response = await alice.PostFormAsync("/Task/Purge",
            new() { ["taskId"] = taskId.ToString() });

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True(await factory.TaskExistsAsync(taskId));
    }

    // The fields TaskItemUpdateViewModel needs to pass validation. Priority and Status are left out,
    // so they bind to their defaults (Low, ToDo).
    private static Dictionary<string, string> UpdateForm(int taskId, int projectId) => new()
    {
        ["Id"] = taskId.ToString(),
        ["ProjectId"] = projectId.ToString(),
        ["Name"] = "Updated task",
        ["DueDate"] = "2026-03-01",
    };

    // Create returns no id, so look the task up by its unique name. IgnoreQueryFilters also counts
    // a soft-deleted one, so nothing can hide a task that was added.
    private async Task<bool> TaskNamedExistsAsync(string name)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await context.TaskItems.IgnoreQueryFilters().AnyAsync(t => t.Name == name);
    }
}
