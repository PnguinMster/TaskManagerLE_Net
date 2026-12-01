using Microsoft.EntityFrameworkCore;
using TaskManagerLE.Data;
using TaskManagerLE.Extensions;
using TaskManagerLE.Models;
using TaskManagerLE.Models.Enums;
using TaskManagerLE.ViewModels;

namespace TaskManagerLE.Services;

public class DashboardService(ApplicationDbContext context, TimeProvider timeProvider)
{
    private const int RecentProjectsLimit = 3;
    private const int UpcomingTasksLimit = 5;

    // Always the signed-in user's own work, admins included (list pages show admins everything),
    // which is why every VisibleTo call here passes isAdmin: false.
    public async Task<DashboardViewModel> GetDashboardAsync(string userId)
    {
        DateOnly today = timeProvider.Today();

        // Every status, archived included, so it also tells us whether the user has any projects at all.
        var projectCounts = await context.ProjectItems
            .AsNoTracking()
            .VisibleTo(userId, isAdmin: false)
            .GroupBy(p => p.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync();

        // Archived projects are put away on purpose, so neither they nor their tasks show on the dashboard.
        IQueryable<TaskItem> openTasks = context.TaskItems
            .AsNoTracking()
            .VisibleTo(userId, isAdmin: false)
            .Where(t =>
                t.Project.Status != ProjectStatus.Archived &&
                !TaskStatusExtensions.FinishedStatuses.Contains(t.Status));

        int pendingTasks = await openTasks.CountAsync();

        int overdueTasks = await openTasks.CountAsync(t => t.DueDate < today);

        int dueTodayTasks = await openTasks.CountAsync(t => t.DueDate == today);

        List<DashboardProjectViewModel> recentProjects = await context.ProjectItems
            .AsNoTracking()
            .VisibleTo(userId, isAdmin: false)
            .Where(p => p.Status != ProjectStatus.Archived)
            .OrderByDescending(p => p.UpdatedAtUtc)
            .Take(RecentProjectsLimit)
            .Select(p => new DashboardProjectViewModel
            {
                Id = p.Id,
                Name = p.Name,
                Status = p.Status,
                UpdatedAtUtc = p.UpdatedAtUtc,
                // Progress rule: see ProjectService.GetProjectCardsAsync.
                CompletedTaskCount = p.Tasks.Count(t => t.Status == TaskStatus.Done),
                TotalTaskCount = p.Tasks.Count(t => t.Status != TaskStatus.Cancelled),
            })
            .ToListAsync();

        // Overdue tasks are included: sorted by due date, they come first, which is where they need to be.
        List<DashboardTaskViewModel> upcomingTasks = await openTasks
            .OrderBy(t => t.DueDate)
            .Take(UpcomingTasksLimit)
            .Select(t => new DashboardTaskViewModel
            {
                Id = t.Id,
                ProjectId = t.ProjectId,
                Name = t.Name,
                ProjectName = t.Project.Name,
                DueDate = t.DueDate,
            })
            .ToListAsync();

        return new DashboardViewModel
        {
            HasAnyProjects = projectCounts.Sum(c => c.Count) > 0,
            // In memory (projectCounts is already a list), so IsFinished works here; EF couldn't translate it.
            OpenProjectCount = projectCounts.Where(c => !c.Status.IsFinished()).Sum(c => c.Count),
            CompletedProjectCount = projectCounts.FirstOrDefault(c => c.Status == ProjectStatus.Completed)?.Count ?? 0,
            PendingTaskCount = pendingTasks,
            OverdueTaskCount = overdueTasks,
            DueTodayTaskCount = dueTodayTasks,
            RecentProjects = recentProjects,
            UpcomingTasks = upcomingTasks,
        };
    }
}
