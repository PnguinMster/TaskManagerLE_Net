using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using TaskManagerLE.Data;
using TaskManagerLE.Models;
using TaskManagerLE.Models.Enums;
using TaskManagerLE.Services;

namespace TaskManagerLE.IntegrationTests;

// Shared setup and checks for the ownership tests. Each one uses its own DI scope, like a request
// would, so reads see what was actually saved instead of an entity cached by an earlier context.
public static class TestData
{
    // Passwords that pass the rules in Program.cs, for CreateUserWithPasswordAsync and the forms.
    public const string Password = "Correct1Pass";
    public const string WrongPassword = "Wrong1Password";

    // For tests that change a password (reset, Profile): the one the user starts with, and the new one.
    public const string OldPassword = "OldPass1word";
    public const string NewPassword = "NewPass1word";

    // Users are real rows because ProjectItem.OwnerId is a foreign key to the users table.
    // The Guid keeps names unique across tests sharing the database.
    public static async Task<string> CreateUserAsync(this TestAppFactory factory, string name) =>
        (await factory.CreateUserCoreAsync(name, password: null)).Id;

    // For tests that go through the real login form (AccountController.Login), which needs a password
    // and the username or email to type in. The password must pass the rules in Program.cs.
    public static async Task<ApplicationUser> CreateUserWithPasswordAsync(
        this TestAppFactory factory, string name, string password) =>
        await factory.CreateUserCoreAsync(name, password);

    // Asks Identity directly whether this is the user's password now, e.g. after a reset or a change.
    public static async Task<bool> CheckPasswordAsync(this TestAppFactory factory, string userId, string password)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        ApplicationUser user = await userManager.FindByIdAsync(userId)
            ?? throw new InvalidOperationException($"User {userId} not found.");
        return await userManager.CheckPasswordAsync(user, password);
    }

    // The user as saved now, e.g. to check an email or username after a Profile change.
    public static async Task<ApplicationUser> FindUserAsync(this TestAppFactory factory, string userId)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        return await userManager.FindByIdAsync(userId)
            ?? throw new InvalidOperationException($"User {userId} not found.");
    }

    private static async Task<ApplicationUser> CreateUserCoreAsync(
        this TestAppFactory factory, string name, string? password)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        // 12 hex characters of a Guid are plenty to stay unique, and keep the name within the app's
        // 30-character limit (UserConstraints), so forms like Profile accept it when it's posted back.
        string userName = $"{name}_{Guid.NewGuid().ToString("N")[..12]}";
        var user = new ApplicationUser { UserName = userName, Email = $"{userName}@example.com" };
        IdentityResult result = password is null
            ? await userManager.CreateAsync(user)
            : await userManager.CreateAsync(user, password);
        Assert.True(result.Succeeded, string.Join(", ", result.Errors.Select(e => e.Description)));

        return user;
    }

    // Planning is what a new ProjectItem gets anyway (the enum's 0 value); pass e.g. Archived to test status rules.
    public static async Task<int> CreateProjectAsync(this TestAppFactory factory, string ownerId,
        ProjectStatus status = ProjectStatus.Planning)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var project = new ProjectItem { Name = "Test project", OwnerId = ownerId, Status = status };
        context.ProjectItems.Add(project);
        await context.SaveChangesAsync();

        return project.Id;
    }

    // Pass a unique name when the test looks for the task on a page: every test in the class shares
    // the database, so "Test task" alone could match another test's task.
    public static async Task<int> CreateTaskAsync(this TestAppFactory factory, int projectId, string name = "Test task")
    {
        using IServiceScope scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        var task = new TaskItem { Name = name, ProjectId = projectId };
        context.TaskItems.Add(task);
        await context.SaveChangesAsync();

        return task.Id;
    }

    // For completion tests: a new task starts as ToDo (the enum's 0 value), so set e.g. InProgress or Done first.
    public static async Task SetTaskStatusAsync(this TestAppFactory factory, int taskId, Models.Enums.TaskStatus status)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();

        TaskItem task = await context.TaskItems.SingleAsync(t => t.Id == taskId);
        task.Status = status;
        await context.SaveChangesAsync();
    }

    // Puts items in the trash through the real services, so the data matches what the app creates
    // (e.g. a project's tasks share its deletion time, which Restore relies on).
    public static async Task SoftDeleteTaskAsync(this TestAppFactory factory, int taskId, string deletedByUserId)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        var taskService = scope.ServiceProvider.GetRequiredService<TaskService>();

        TaskItem task = await taskService.GetTaskWithProjectAsync(taskId)
            ?? throw new InvalidOperationException($"Task {taskId} not found.");
        await taskService.DeleteTaskAsync(task, deletedByUserId);
    }

    public static async Task SoftDeleteProjectAsync(this TestAppFactory factory, int projectId, string deletedByUserId)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        var projectService = scope.ServiceProvider.GetRequiredService<ProjectService>();

        ProjectItem project = await projectService.GetProjectWithTasksAsync(projectId)
            ?? throw new InvalidOperationException($"Project {projectId} not found.");
        await projectService.DeleteProjectAsync(project, deletedByUserId);
    }

    // For Purge tests: FindTaskAsync/FindProjectAsync throw once the row is gone.
    public static async Task<bool> TaskExistsAsync(this TestAppFactory factory, int taskId)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await context.TaskItems.IgnoreQueryFilters().AnyAsync(t => t.Id == taskId);
    }

    public static async Task<bool> ProjectExistsAsync(this TestAppFactory factory, int projectId)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await context.ProjectItems.IgnoreQueryFilters().AnyAsync(p => p.Id == projectId);
    }

    // IgnoreQueryFilters also finds soft-deleted rows, which the global filter would hide.
    public static async Task<ProjectItem> FindProjectAsync(this TestAppFactory factory, int projectId)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await context.ProjectItems.IgnoreQueryFilters().AsNoTracking().SingleAsync(p => p.Id == projectId);
    }

    public static async Task<TaskItem> FindTaskAsync(this TestAppFactory factory, int taskId)
    {
        using IServiceScope scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        return await context.TaskItems.IgnoreQueryFilters().AsNoTracking().SingleAsync(t => t.Id == taskId);
    }
}
