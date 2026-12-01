namespace TaskManagerLE.ViewModels;

// What the shared _PasswordMatch partial needs: the ids of the new-password box and the box that repeats it.
public record PasswordMatchViewModel(string PasswordId, string ConfirmId);
