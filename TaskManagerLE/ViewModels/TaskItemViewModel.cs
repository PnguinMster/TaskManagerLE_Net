using System.ComponentModel.DataAnnotations;
using TaskManagerLE.Models;
using TaskManagerLE.Models.Enums;

namespace TaskManagerLE.ViewModels;

public abstract class TaskItemViewModelBase
{
    [Display(Name = "Project")]
    public int ProjectId { get; set; }

    // The UI calls this field "Title"; [Display] makes labels and default error messages say so too.
    [Display(Name = "Title")]
    [Required(ErrorMessage = "Task title is required.")]
    [MaxLength(ItemConstraints.NameMaxLength)]
    public string Name { get; set; } = string.Empty;

    // string? (not string) so MVC doesn't treat it as implicitly [Required]; the form says "Optional".
    [MaxLength(ItemConstraints.DescriptionMaxLength)]
    [DataType(DataType.MultilineText)]
    public string? Description { get; set; }

    [EnumDataType(typeof(TaskPriority))]
    public TaskPriority Priority { get; set; }

    [EnumDataType(typeof(TaskStatus))]
    public TaskStatus Status { get; set; }

    [Display(Name = "Due date")]
    public DateOnly DueDate { get; set; }
}

// Same as ProjectItemCreateViewModel: the rendering page sets DueDate to today
// (see Task/Index.cshtml and Project/Detail.cshtml).
public class TaskItemCreateViewModel : TaskItemViewModelBase
{
    // New tasks start at Medium instead of the enum's first value (Low). Set here, not on the base
    // class, so editing a task always shows its saved priority. Model binding runs after the
    // constructor, so a priority the user picked still wins.
    public TaskItemCreateViewModel()
    {
        Priority = TaskPriority.Medium;
    }
}

public class TaskItemUpdateViewModel : TaskItemViewModelBase
{
    public int Id { get; set; }
}
