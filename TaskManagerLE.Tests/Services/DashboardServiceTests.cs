using Microsoft.Extensions.Time.Testing;
using TaskManagerLE.Data;
using TaskManagerLE.Models;
using TaskManagerLE.Models.Enums;
using TaskManagerLE.Services;
using TaskManagerLE.ViewModels;
using TaskStatus = TaskManagerLE.Models.Enums.TaskStatus;

namespace TaskManagerLE.Tests.Services;

// Service tests for DashboardService (the Home page) against a real (SQLite, in-memory) database.
// xUnit creates a new instance of this class for every test, so each test gets its own empty database.
public sealed class DashboardServiceTests : IDisposable
{
    private const string Alice = "alice";
    private const string Bob = "bob";

    // "Today" for every test. FakeTimeProvider's local time zone is UTC, so Today() is March 10.
    private static readonly DateOnly Today = new(2026, 3, 10);

    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 3, 10, 12, 0, 0, TimeSpan.Zero));
    private readonly TestDatabase _db;

    public DashboardServiceTests()
    {
        _db = new TestDatabase(_time);
        // Projects need a real owner row: SQLite enforces the foreign key to AspNetUsers.
        using ApplicationDbContext context = _db.CreateContext();
        context.Users.AddRange(
            new ApplicationUser { Id = Alice, UserName = Alice },
            new ApplicationUser { Id = Bob, UserName = Bob });
        context.SaveChanges();
    }

    public void Dispose() => _db.Dispose();

    [Fact]
    public async Task GetDashboardAsync_OpenTasks_CountsOverdueDueTodayAndPending()
    {
        // Arrange: one task before today, two on today, one later.
        ProjectItem project = await AddProjectAsync(Alice, "Work");
        await AddTaskAsync(project, "Overdue", Today.AddDays(-1));
        await AddTaskAsync(project, "Today 1", Today);
        await AddTaskAsync(project, "Today 2", Today);
        await AddTaskAsync(project, "Later", Today.AddDays(10));

        // Act
        DashboardViewModel dashboard = await CreateService().GetDashboardAsync(Alice);

        // Assert: pending counts every open task, whatever its due date.
        Assert.Equal(4, dashboard.PendingTaskCount);
        Assert.Equal(1, dashboard.OverdueTaskCount);
        Assert.Equal(2, dashboard.DueTodayTaskCount);
    }

    [Fact]
    public async Task GetDashboardAsync_ArchivedProjectsAndFinishedTasks_AreLeftOut()
    {
        // Arrange: every task is overdue, so any that wrongly counted would show up in OverdueTaskCount too.
        ProjectItem active = await AddProjectAsync(Alice, "Active", ProjectStatus.Active);
        await AddTaskAsync(active, "Open", Today.AddDays(-1));
        await AddTaskAsync(active, "Done", Today.AddDays(-1), TaskStatus.Done);
        await AddTaskAsync(active, "Cancelled", Today.AddDays(-1), TaskStatus.Cancelled);
        ProjectItem archived = await AddProjectAsync(Alice, "Archived", ProjectStatus.Archived);
        await AddTaskAsync(archived, "Open in archived", Today.AddDays(-1));

        // Act
        DashboardViewModel dashboard = await CreateService().GetDashboardAsync(Alice);

        // Assert: only "Open" in the active project counts.
        Assert.Equal(1, dashboard.PendingTaskCount);
        Assert.Equal(1, dashboard.OverdueTaskCount);
        Assert.Equal(["Open"], dashboard.UpcomingTasks.Select(t => t.Name));
        Assert.Equal(["Active"], dashboard.RecentProjects.Select(p => p.Name));
        // Archived counts as finished, but it still means the user has projects (no "first project" card).
        Assert.Equal(1, dashboard.OpenProjectCount);
        Assert.True(dashboard.HasAnyProjects);
    }

    // The service only takes a userId, with no isAdmin, so an admin gets the same answer as anyone:
    // their own items only. This test pins that another user's items never leak in.
    [Fact]
    public async Task GetDashboardAsync_OtherUsersItems_AreNotCounted()
    {
        // Arrange
        ProjectItem alices = await AddProjectAsync(Alice, "Alice's");
        await AddTaskAsync(alices, "Alice's task", Today);
        ProjectItem bobs = await AddProjectAsync(Bob, "Bob's");
        await AddTaskAsync(bobs, "Bob's task", Today);

        // Act
        DashboardViewModel dashboard = await CreateService().GetDashboardAsync(Alice);

        // Assert
        Assert.Equal(1, dashboard.PendingTaskCount);
        Assert.Equal(1, dashboard.DueTodayTaskCount);
        Assert.Equal(1, dashboard.OpenProjectCount);
        Assert.Equal(["Alice's"], dashboard.RecentProjects.Select(p => p.Name));
        Assert.Equal(["Alice's task"], dashboard.UpcomingTasks.Select(t => t.Name));
    }

    [Fact]
    public async Task GetDashboardAsync_FourProjects_ReturnsThreeMostRecentlyUpdated()
    {
        // Arrange: the context stamps UpdatedAtUtc from _time, so move the clock between saves
        // to give each project a different time. "First" is the oldest.
        foreach (string name in new[] { "First", "Second", "Third", "Fourth" })
        {
            await AddProjectAsync(Alice, name);
            _time.Advance(TimeSpan.FromMinutes(1));
        }

        // Act
        DashboardViewModel dashboard = await CreateService().GetDashboardAsync(Alice);

        // Assert: capped at 3, most recently updated first.
        Assert.Equal(["Fourth", "Third", "Second"], dashboard.RecentProjects.Select(p => p.Name));
    }

    [Fact]
    public async Task GetDashboardAsync_SixOpenTasks_ReturnsFiveSoonestWithOverdueFirst()
    {
        // Arrange: added out of order, so the result's order must come from the query, not the insert order.
        ProjectItem project = await AddProjectAsync(Alice, "Work");
        await AddTaskAsync(project, "In 5 days", Today.AddDays(5));
        await AddTaskAsync(project, "In 30 days", Today.AddDays(30));
        await AddTaskAsync(project, "Today", Today);
        await AddTaskAsync(project, "3 days late", Today.AddDays(-3));
        await AddTaskAsync(project, "Tomorrow", Today.AddDays(1));
        await AddTaskAsync(project, "1 day late", Today.AddDays(-1));

        // Act
        DashboardViewModel dashboard = await CreateService().GetDashboardAsync(Alice);

        // Assert: capped at 5, soonest due first, so overdue tasks lead and the latest one is dropped.
        Assert.Equal(["3 days late", "1 day late", "Today", "Tomorrow", "In 5 days"],
            dashboard.UpcomingTasks.Select(t => t.Name));
        // The count isn't capped: it's every open task.
        Assert.Equal(6, dashboard.PendingTaskCount);
    }

    // ---------- Helpers ----------

    // A new context per call, so every service call works like a fresh web request.
    private DashboardService CreateService() => new(_db.CreateContext(), _time);

    private async Task<ProjectItem> AddProjectAsync(string ownerId, string name,
        ProjectStatus status = ProjectStatus.Planning)
    {
        var project = new ProjectItem { Name = name, OwnerId = ownerId, Status = status };

        using ApplicationDbContext context = _db.CreateContext();
        context.ProjectItems.Add(project);
        await context.SaveChangesAsync();
        return project;
    }

    private async Task AddTaskAsync(ProjectItem project, string name, DateOnly dueDate,
        TaskStatus status = TaskStatus.ToDo)
    {
        var task = new TaskItem { Name = name, ProjectId = project.Id, DueDate = dueDate, Status = status };

        using ApplicationDbContext context = _db.CreateContext();
        context.TaskItems.Add(task);
        await context.SaveChangesAsync();
    }
}
