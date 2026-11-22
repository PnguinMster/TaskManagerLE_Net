using TaskManagerLE.Helpers;
using TaskManagerLE.Models.Enums;

namespace TaskManagerLE.ViewModels;

// What the shared _ProgressBar partial needs, so project cards, list rows and the home page all show
// progress the same way. Status picks the colour; ProjectName goes into the screen reader label.
public record ProgressBarViewModel(
    int CompletedTaskCount,
    int TotalTaskCount,
    ProjectStatus Status,
    string ProjectName)
{
    // Worked out from the counts, so it can never disagree with them.
    public int Percent => ProgressMath.Percent(CompletedTaskCount, TotalTaskCount);
}
