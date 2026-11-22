using TaskManagerLE.Extensions;
using TaskManagerLE.Models.Enums;

namespace TaskManagerLE.ViewModels;

public class ProjectCardViewModel
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public ProjectStatus Status { get; init; }
    public string Description { get; init; } = string.Empty;
    public int CompletedTaskCount { get; init; }
    public int TotalTaskCount { get; init; }
    public DateOnly DueDate { get; init; }

    // Ready-made model for the _ProgressBar partial (and its Percent for the sort/filter data attribute).
    public ProgressBarViewModel Progress => new(CompletedTaskCount, TotalTaskCount, Status, Name);

    public bool IsFinished => Status.IsFinished();

    public DueGroup GetDueGroup(DateOnly today) => DueDate.GetDueGroup(today, IsFinished);
}
