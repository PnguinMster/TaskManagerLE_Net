using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskManagerLE.Authorization;
using TaskManagerLE.Models;
using TaskManagerLE.Models.Enums;
using TaskManagerLE.Services;
using TaskManagerLE.ViewModels;

namespace TaskManagerLE.Controllers;

[Authorize]
public class TaskController(
    TaskService taskService,
    ProjectService projectService,
    IAuthorizationService authorizationService) : ItemControllerBase(authorizationService)
{
    // showArchived comes from the query string (?showArchived=true); missing means false, so archived
    // projects' tasks are hidden by default.
    [HttpGet]
    public async Task<IActionResult> Index(bool showArchived = false)
    {
        string userId = User.GetUserId();
        bool isAdmin = User.IsAdmin();
        TaskListViewModel model = await taskService.GetTaskListAsync(userId, isAdmin, showArchived);
        ViewData["AvailableProjects"] =
            await projectService.GetProjectCardsAsync(userId, isAdmin);

        return View(model);
    }

    // Sent with fetch, like ProjectController.Create: errors go back as JSON so the modal stays open,
    // and on success site.js reloads the page the modal is on (Tasks or a project's board).
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(TaskItemCreateViewModel model)
    {
        ProjectItem? projectItem = await LoadAuthorizedAsync(
            projectService.GetProjectAsync(model.ProjectId));

        if (projectItem is null)
            return NotFound();

        if (!ModelState.IsValid)
            return ValidationProblem();

        await taskService.AddTaskAsync(model);
        this.ShowToast(ToastKind.Success, "Task created",
            $"{model.Name} was added to {projectItem.Name}.");
        return Ok();
    }

    // Sent with fetch, like Create: errors go back as JSON and on success site.js reloads the page
    // the modal is on (Tasks or a project's board).
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(TaskItemUpdateViewModel model)
    {
        TaskItem? taskItem = await LoadAuthorizedAsync(taskService.GetTaskWithProjectAsync(model.Id), t => t.Project);
        if (taskItem is null)
            return NotFound();

        // Moving to another project: that project must be the user's too (same ownership rule as everywhere),
        // or a crafted form could put a task into someone else's project.
        ProjectItem? targetProject = null;
        if (model.ProjectId != taskItem.ProjectId) {
            targetProject = await LoadAuthorizedAsync(projectService.GetProjectAsync(model.ProjectId));
            if (targetProject is null)
                return NotFound();
        }

        if (!ModelState.IsValid)
            return ValidationProblem();

        await taskService.UpdateTaskAsync(taskItem, model);

        // The task leaves the board it was on, so say where it went. TempData is saved with any
        // response, not just redirects, so the toast shows after site.js reloads the page.
        if (targetProject is not null)
            this.ShowToast(ToastKind.Success, "Task moved",
                $"{taskItem.Name} is now in {targetProject.Name}.");
        else
            this.ShowToast(ToastKind.Success, "Task saved", $"{taskItem.Name} was updated.");

        return Ok();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int taskId, string? returnUrl)
    {
        TaskItem? taskItem = await LoadAuthorizedAsync(taskService.GetTaskWithProjectAsync(taskId), t => t.Project);
        if (taskItem is null)
            return NotFound();

        await taskService.DeleteTaskAsync(taskItem, deletedByUserId: User.GetUserId());

        // Back to the page the delete came from (Tasks or a project's board), and Undo returns there too.
        string backUrl = this.LocalUrlOr(returnUrl, Url.Action(nameof(Index))!);

        this.ShowToast(ToastKind.Info, "Task moved to Trash",
            $"{taskItem.Name} can be restored from the Trash.",
            actionLabel: "Undo",
            actionUrl: Url.Action(nameof(Restore), new { taskId, returnUrl = backUrl }));
        return LocalRedirect(backUrl);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleCompletion(int taskId, string? returnUrl)
    {
        TaskItem? taskItem = await LoadAuthorizedAsync(
            taskService.GetTaskWithProjectAsync(taskId),
            t => t.Project);

        if (taskItem is null)
            return NotFound();

        TaskStatus previousStatus = taskItem.Status;
        await taskService.ToggleCompletionAsync(taskItem);

        // Checked once here, then used for both the redirect and Undo (same as Delete).
        string backUrl = this.LocalUrlOr(returnUrl,
            Url.Action(nameof(ProjectController.Detail), "Project", new { projectId = taskItem.ProjectId })!);

        // Both directions offer Undo, so a stray click is easy to take back (on Home a completed task
        // also drops off the list, so the checkbox isn't there to click again).
        string? undoUrl = Url.Action(nameof(UndoCompletion), new { taskId, previousStatus, returnUrl = backUrl });
        if (taskItem.Status == TaskStatus.Done)
            this.ShowToast(ToastKind.Success, "Task completed",
                $"{taskItem.Name} is done.",
                actionLabel: "Undo",
                actionUrl: undoUrl);
        else
            this.ShowToast(ToastKind.Info, "Task reopened",
                $"{taskItem.Name} is back to To do.",
                actionLabel: "Undo",
                actionUrl: undoUrl);

        return LocalRedirect(backUrl);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UndoCompletion(int taskId, TaskStatus previousStatus, string? returnUrl)
    {
        // An undefined number (e.g. 99) fails model binding, which leaves previousStatus at its default
        // (ToDo) and records the error in ModelState. So check ModelState too: Enum.IsDefined alone
        // would see ToDo and let the request through.
        if (!ModelState.IsValid || !Enum.IsDefined(previousStatus))
            return BadRequest();

        TaskItem? taskItem = await LoadAuthorizedAsync(taskService.GetTaskWithProjectAsync(taskId), t => t.Project);
        if (taskItem is null)
            return NotFound();

        // Undoes either direction of ToggleCompletion. The toggle set Done, unless the task was
        // already Done (then it set To do). Only undo if the task still has that status: if it was
        // changed since (e.g. edited in another tab), that newer change wins.
        TaskStatus statusAfterToggle = previousStatus == TaskStatus.Done ? TaskStatus.ToDo : TaskStatus.Done;
        if (taskItem.Status == statusAfterToggle)
            await taskService.UndoCompletionAsync(taskItem, previousStatus);

        return this.RedirectToLocal(returnUrl, RedirectToAction(nameof(HomeController.Index), "Home"));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int taskId, string? returnUrl)
    {
        TaskItem? taskItem = await LoadAuthorizedAsync(taskService.GetDeletedTaskAsync(taskId), t => t.Project);
        if (taskItem is null)
            return NotFound();

        await taskService.RestoreTaskAsync(taskItem);
        this.ShowToast(ToastKind.Success, "Task restored", $"{taskItem.Name} is back.");

        return this.RedirectToLocal(returnUrl, RedirectToAction(nameof(TrashController.Index), "Trash"));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Purge(int taskId, string? returnUrl)
    {
        TaskItem? taskItem = await LoadAuthorizedAsync(taskService.GetDeletedTaskAsync(taskId), t => t.Project);
        if (taskItem is null)
            return NotFound();

        await taskService.PurgeTaskAsync(taskItem);

        // No Undo: the row is gone from the database.
        this.ShowToast(ToastKind.Info, "Task deleted",
            $"{taskItem.Name} was permanently deleted.");

        // The Trash page sends a returnUrl.
        return this.RedirectToLocal(returnUrl, RedirectToAction(nameof(TrashController.Index), "Trash"));
    }
}
