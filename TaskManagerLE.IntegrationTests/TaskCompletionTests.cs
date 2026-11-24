using System.Net;
using TaskStatus = TaskManagerLE.Models.Enums.TaskStatus;

namespace TaskManagerLE.IntegrationTests;

// The checkbox on Home, Tasks and a project's board (ToggleCompletion), and the toast's Undo (UndoCompletion).
// All tests in this class share one app and database, so each test creates its own users and data.
public class TaskCompletionTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    [Fact]
    public async Task ToggleCompletion_InProgressTask_SetsDoneAndRedirectsToReturnUrl()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(aliceId);
        int taskId = await factory.CreateTaskAsync(projectId);
        await factory.SetTaskStatusAsync(taskId, TaskStatus.InProgress);
        HttpClient alice = factory.CreateClientFor(aliceId);

        // Act
        HttpResponseMessage response = await alice.PostFormAsync("/Task/ToggleCompletion",
            new() { ["taskId"] = taskId.ToString(), ["returnUrl"] = "/Task" });

        // Assert: back to the page the checkbox was on.
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/Task", response.Headers.Location?.OriginalString);
        Assert.Equal(TaskStatus.Done, (await factory.FindTaskAsync(taskId)).Status);
    }

    [Fact]
    public async Task ToggleCompletion_DoneTask_SetsToDo()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(aliceId);
        int taskId = await factory.CreateTaskAsync(projectId);
        await factory.SetTaskStatusAsync(taskId, TaskStatus.Done);
        HttpClient alice = factory.CreateClientFor(aliceId);

        // Act
        HttpResponseMessage response = await alice.PostFormAsync("/Task/ToggleCompletion",
            new() { ["taskId"] = taskId.ToString() });

        // Assert: unticking always goes to To do; only Undo remembers the status from before.
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(TaskStatus.ToDo, (await factory.FindTaskAsync(taskId)).Status);
    }

    [Fact]
    public async Task UndoCompletion_AfterComplete_RestoresPreviousStatus()
    {
        // Arrange: complete the task through the real action, like ticking the box.
        string aliceId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(aliceId);
        int taskId = await factory.CreateTaskAsync(projectId);
        await factory.SetTaskStatusAsync(taskId, TaskStatus.InProgress);
        HttpClient alice = factory.CreateClientFor(aliceId);
        await alice.PostFormAsync("/Task/ToggleCompletion", new() { ["taskId"] = taskId.ToString() });

        // Act: the same values the toast's Undo link carries.
        HttpResponseMessage response = await alice.PostFormAsync("/Task/UndoCompletion", new()
        {
            ["taskId"] = taskId.ToString(),
            ["previousStatus"] = ((int)TaskStatus.InProgress).ToString(),
        });

        // Assert
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(TaskStatus.InProgress, (await factory.FindTaskAsync(taskId)).Status);
    }

    [Fact]
    public async Task UndoCompletion_UndefinedStatus_ReturnsBadRequest()
    {
        // Arrange
        string aliceId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(aliceId);
        int taskId = await factory.CreateTaskAsync(projectId);
        await factory.SetTaskStatusAsync(taskId, TaskStatus.Done);
        HttpClient alice = factory.CreateClientFor(aliceId);

        // Act: model binding accepts any number for an enum, so a crafted form can send 99.
        HttpResponseMessage response = await alice.PostFormAsync("/Task/UndoCompletion",
            new() { ["taskId"] = taskId.ToString(), ["previousStatus"] = "99" });

        // Assert: refused, and the task isn't left with a status that doesn't exist.
        Assert.Equal(TaskStatus.Done, (await factory.FindTaskAsync(taskId)).Status);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UndoCompletion_TaskNoLongerDone_LeavesStatusAlone()
    {
        // Arrange: the task was completed, then moved to Review (e.g. edited in another tab).
        string aliceId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(aliceId);
        int taskId = await factory.CreateTaskAsync(projectId);
        await factory.SetTaskStatusAsync(taskId, TaskStatus.Review);
        HttpClient alice = factory.CreateClientFor(aliceId);

        // Act: the old toast's Undo is clicked anyway.
        HttpResponseMessage response = await alice.PostFormAsync("/Task/UndoCompletion", new()
        {
            ["taskId"] = taskId.ToString(),
            ["previousStatus"] = ((int)TaskStatus.InProgress).ToString(),
        });

        // Assert: the newer change wins, and the user is still sent back normally.
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal(TaskStatus.Review, (await factory.FindTaskAsync(taskId)).Status);
    }
}
