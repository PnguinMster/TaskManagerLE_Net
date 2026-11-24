namespace TaskManagerLE.ViewModels;

// Settings for the shared _ConfirmDialog partial (move to trash, delete forever).
// `required` makes the compiler insist every caller sets each one.
public class ConfirmDialogViewModel
{
    // Element ids are "<IdPrefix>-dialog", "-title", "-message", "-detail", "-ok", "-cancel" (site.js, setUpConfirmDialog).
    public required string IdPrefix { get; init; }
    public required string Title { get; init; }

    // One sentence under the title. The item's name is shown in the summary box, so don't repeat it here.
    public required string Message { get; init; }

    // Short line under the summary box, e.g. "You can restore it from the Trash at any time."
    public required string Note { get; init; }
    public required string ConfirmLabel { get; init; }

    // "btn-soft-danger" for reversible (trash), "btn-danger" for permanent (purge).
    public required string ConfirmButtonClass { get; init; }

    // Partial for the small icon in the summary row: "_FolderIcon" or "_TaskIcon".
    public required string SummaryIconPartial { get; init; }

    // True when the action can't be undone: the Note gets a warning icon and rose text instead of the restore icon.
    public bool IsPermanent { get; init; }
}
