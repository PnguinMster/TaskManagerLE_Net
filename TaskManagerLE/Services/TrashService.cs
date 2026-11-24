using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using TaskManagerLE.Data;
using TaskManagerLE.Extensions;
using TaskManagerLE.Models;
using TaskManagerLE.ViewModels;

namespace TaskManagerLE.Services;

public class TrashService(ApplicationDbContext context, TimeProvider timeProvider)
{
    public async Task<TrashSummaryViewModel> GetSummaryAsync(string userId, bool isAdmin) =>
        new()
        {
            ProjectCount = await TrashedProjects(userId, isAdmin).CountAsync(),
            TaskCount = await TrashedTasks(userId, isAdmin).CountAsync(),
            Items = await GetItemsAsync(userId, isAdmin)
        };

    private async Task<List<TrashItemViewModel>> GetItemsAsync(string userId, bool isAdmin)
    {
        List<TrashItemViewModel> projects = await TrashedProjects(userId, isAdmin)
            .AsNoTracking()
            .Select(p => new TrashItemViewModel
            {
                IsProject = true,
                Id = p.Id,
                Name = p.Name,
                DeletedAtUtc = p.DeletedAtUtc,
                // The tasks that come back when the project is restored, which is what the row's "N tasks inside"
                // and the page's "Restoring a project brings back the tasks inside it" promise. Same rule as
                // ProjectService.RestoreProjectAsync: keep the two in step. That's the tasks deleted along with the
                // project (same DeletedAtUtc), plus any not deleted themselves (only hidden by their deleted project).
                // A task trashed on its own before its project stays in the Trash. Cancelled ones count too:
                // unlike the progress count (ProjectService.GetProjectCardsAsync), this is every task that returns.
                TaskCount = p.Tasks.Count(t => !t.IsDeleted || t.DeletedAtUtc == p.DeletedAtUtc)
            })
            .ToListAsync();

        // Only tasks deleted on their own. Tasks of a deleted project come back with the project,
        // and restoring one alone would leave it hidden under a still-deleted project.
        // TrashedTasks minus the ones whose project is deleted leaves exactly the tasks deleted on their own.
        List<TrashItemViewModel> tasks = await TrashedTasks(userId, isAdmin)
            .Where(t => !t.Project.IsDeleted)
            .AsNoTracking()
            .Select(t => new TrashItemViewModel
            {
                IsProject = false,
                Id = t.Id,
                Name = t.Name,
                DeletedAtUtc = t.DeletedAtUtc,
                ProjectId = t.ProjectId,
                ProjectName = t.Project.Name
            })
            .ToListAsync();

        // Two small lists, merged in memory so projects and tasks sort together.
        return projects
            .Concat(tasks)
            .OrderByDescending(item => item.DeletedAtUtc)
            .ToList();
    }

    // Hard delete (purge) of everything in the user's trash. Only called from the Trash flow.
    public async Task EmptyTrashAsync(string userId, bool isAdmin)
    {
        // EnableRetryOnFailure (Program.cs) refuses a transaction we open ourselves, because it can't
        // retry half of one. Running the whole transaction inside the execution strategy lets it
        // retry the block as one unit instead.
        IExecutionStrategy strategy = context.Database.CreateExecutionStrategy();

        await strategy.ExecuteAsync(async () =>
        {
            // One transaction so we never end up with the tasks gone but their projects still there.
            await using IDbContextTransaction transaction = await context.Database.BeginTransactionAsync();

            // Tasks first: they reference their project.
            await TrashedTasks(userId, isAdmin).ExecuteDeleteAsync();
            await TrashedProjects(userId, isAdmin).ExecuteDeleteAsync();

            await transaction.CommitAsync();
        });
    }

    // Brings back everything in the user's trash. Returns what was restored, so it can be undone.
    public async Task<RestoreAllResult> RestoreAllAsync(string userId, bool isAdmin)
    {
        // Loaded and restored one by one (not ExecuteUpdateAsync) so SaveChangesAsync sets UpdatedAtUtc.
        List<ProjectItem> projects = await TrashedProjects(userId, isAdmin).ToListAsync();
        // Only tasks that are deleted themselves; tasks that were only hidden by their project
        // come back when the project does.
        List<TaskItem> tasks = await TrashedTasks(userId, isAdmin)
            .Where(t => t.IsDeleted)
            .ToListAsync();

        // Taken before Restore() clears the deletion fields.
        RestoreAllResult result = new(
            projects.Select(TakeSnapshot).ToList(),
            tasks.Select(TakeSnapshot).ToList());

        foreach (ProjectItem project in projects)
            project.Restore();
        foreach (TaskItem task in tasks)
            task.Restore();

        // One SaveChangesAsync is one transaction: either everything comes back or nothing does.
        await context.SaveChangesAsync();
        return result;
    }

    // Undo for Restore all: moves the same items back to the Trash with their original deletion
    // time and user. Items already deleted again (or no longer the user's) are skipped.
    // Returns how many projects and tasks went back.
    public async Task<(int Projects, int Tasks)> UndoRestoreAllAsync(RestoreAllResult restored, string userId, bool isAdmin)
    {
        Dictionary<int, TrashedItemSnapshot> projectSnapshots = restored.Projects.ToDictionary(s => s.Id);
        Dictionary<int, TrashedItemSnapshot> taskSnapshots = restored.Tasks.ToDictionary(s => s.Id);
        List<int> projectIds = [.. projectSnapshots.Keys];
        List<int> taskIds = [.. taskSnapshots.Keys];

        // No IgnoreQueryFilters: the global filter already limits this to items not in the Trash.
        List<ProjectItem> projects = await context.ProjectItems
            .Where(p => projectIds.Contains(p.Id))
            .VisibleTo(userId, isAdmin)
            .ToListAsync();
        List<TaskItem> tasks = await context.TaskItems
            .Where(t => taskIds.Contains(t.Id))
            .VisibleTo(userId, isAdmin)
            .ToListAsync();

        DateTime nowUtc = timeProvider.UtcNow();
        foreach (ProjectItem project in projects)
            PutBackInTrash(project, projectSnapshots[project.Id], userId, nowUtc);
        foreach (TaskItem task in tasks)
            PutBackInTrash(task, taskSnapshots[task.Id], userId, nowUtc);

        await context.SaveChangesAsync();
        return (projects.Count, tasks.Count);
    }

    private static TrashedItemSnapshot TakeSnapshot(ItemBase item) =>
        new(item.Id, item.DeletedAtUtc, item.DeletedByUserId);

    // Deleted rows normally have both values; the fallbacks only cover older rows that might not.
    private static void PutBackInTrash(ItemBase item, TrashedItemSnapshot snapshot, string userId, DateTime nowUtc) =>
        item.SoftDelete(snapshot.DeletedByUserId ?? userId, snapshot.DeletedAtUtc ?? nowUtc);

    // "Trashed" = what the user's Trash page holds, limited to their own items (admins: everyone's).
    // ProjectService/TaskService use "Deleted" for just the item's own IsDeleted flag, any owner.
    private IQueryable<ProjectItem> TrashedProjects(string userId, bool isAdmin) =>
        context.ProjectItems
            .IgnoreQueryFilters()
            .Where(p => p.IsDeleted)
            .VisibleTo(userId, isAdmin);

    // A task is in the trash when it was deleted itself or when its project was deleted
    // (so this is wider than "deleted tasks"). Ownership comes from the parent project, like everywhere else.
    private IQueryable<TaskItem> TrashedTasks(string userId, bool isAdmin) =>
        context.TaskItems
            .IgnoreQueryFilters()
            .Where(t => t.IsDeleted || t.Project.IsDeleted)
            .VisibleTo(userId, isAdmin);
}
