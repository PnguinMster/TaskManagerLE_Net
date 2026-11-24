using System.Net;

namespace TaskManagerLE.IntegrationTests;

// The Trash page's own actions (Restore all and its Undo, Empty Trash), for a regular user.
// What an admin's Trash reaches is in AdminAccessTests.
// All tests in this class share one app and database, so each test creates its own users and data.
public class TrashTests(TestAppFactory factory) : IClassFixture<TestAppFactory>
{
    // Restore all saves what it restored in TempData, and Undo reads it. Reading TempData removes the
    // entry, so a second click on the same Undo (a double click, or an old toast) must do nothing.
    [Fact]
    public async Task UndoRestoreAll_SecondClick_DoesNothing()
    {
        // Arrange: a task in the Trash, restored with Restore all, then put back by the first Undo.
        // The test client keeps cookies like a browser, so TempData (a cookie) carries between requests.
        string aliceId = await factory.CreateUserAsync("alice");
        int projectId = await factory.CreateProjectAsync(aliceId);
        int taskId = await factory.CreateTaskAsync(projectId);
        await factory.SoftDeleteTaskAsync(taskId, deletedByUserId: aliceId);
        HttpClient alice = factory.CreateClientFor(aliceId);

        await alice.PostFormAsync("/Trash/RestoreAll", []);
        HttpResponseMessage firstUndo = await alice.PostFormAsync("/Trash/UndoRestoreAll", []);
        Assert.Equal(HttpStatusCode.Redirect, firstUndo.StatusCode);
        Assert.True((await factory.FindTaskAsync(taskId)).IsDeleted);

        // Restore the task again on its own. Now a second Undo would have something to undo,
        // so the test can tell "ignored" apart from "nothing left to do".
        await alice.PostFormAsync("/Task/Restore", new() { ["taskId"] = taskId.ToString() });
        Assert.False((await factory.FindTaskAsync(taskId)).IsDeleted);

        // Act: the same Undo again.
        HttpResponseMessage secondUndo = await alice.PostFormAsync("/Trash/UndoRestoreAll", []);

        // Assert: still a normal redirect to the Trash, and the task stays restored.
        Assert.Equal(HttpStatusCode.Redirect, secondUndo.StatusCode);
        Assert.False((await factory.FindTaskAsync(taskId)).IsDeleted);
    }
}
