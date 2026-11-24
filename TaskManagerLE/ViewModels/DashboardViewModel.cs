using TaskManagerLE.Models.Enums;

namespace TaskManagerLE.ViewModels;

public class DashboardViewModel
{
    // Any status, archived included. RecentProjects can't answer this, since it leaves archived ones out.
    public bool HasAnyProjects { get; init; }

    // Not finished (ProjectStatusExtensions.IsFinished): what the Projects page's "Open" view shows.
    public int OpenProjectCount { get; init; }
    public int PendingTaskCount { get; init; }
    public int OverdueTaskCount { get; init; }
    public int DueTodayTaskCount { get; init; }
    public int CompletedProjectCount { get; init; }

    public IReadOnlyList<DashboardProjectViewModel> RecentProjects { get; init; } = [];
    public IReadOnlyList<DashboardTaskViewModel> UpcomingTasks { get; init; } = [];
}

public class DashboardProjectViewModel
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public int TotalTaskCount { get; init; }
    public int CompletedTaskCount { get; init; }

    public ProjectStatus Status { get; init; }
    public DateTime UpdatedAtUtc { get; init; }

    // Ready-made model for the _ProgressBar partial, same as ProjectCardViewModel.Progress.
    public ProgressBarViewModel Progress => new(CompletedTaskCount, TotalTaskCount, Status, Name);
}

public class DashboardTaskViewModel
{
    public int Id { get; init; }
    public int ProjectId { get; init; }
    public string Name { get; init; } = string.Empty;
    public string ProjectName { get; init; } = string.Empty;
    public TaskPriority Priority { get; init; }
    public DateOnly DueDate { get; init; }
}
