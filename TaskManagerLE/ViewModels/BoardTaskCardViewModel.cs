namespace TaskManagerLE.ViewModels;

// What the _BoardTaskCard partial needs: the task, plus the project it belongs to
// (the edit modal and the "Move to Trash" detail both show the project).
public record BoardTaskCardViewModel(ProjectDetailTaskViewModel Task, int ProjectId, string ProjectName);
