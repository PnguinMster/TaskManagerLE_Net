using TaskManagerLE.Models.Enums;

namespace TaskManagerLE.Extensions;

public static class DueGroupExtensions
{
    // How far ahead counts as "due soon" (DueGroup.ThisWeek): the next 7 days, today not included.
    private const int DueSoonDays = 7;

    // The one due-date rule for projects and tasks. "today" is passed in (views get it from
    // TimeProvider.Today()) so the whole app agrees on it.
    public static DueGroup GetDueGroup(this DateOnly dueDate, DateOnly today, bool isFinished)
    {
        if (isFinished) return DueGroup.Finished;
        if (dueDate < today) return DueGroup.Overdue;
        if (dueDate == today) return DueGroup.Today;
        if (dueDate <= today.AddDays(DueSoonDays)) return DueGroup.ThisWeek;
        return DueGroup.Later;
    }
}
