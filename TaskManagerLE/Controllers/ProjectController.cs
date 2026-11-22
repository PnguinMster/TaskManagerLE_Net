using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskManagerLE.Authorization;
using TaskManagerLE.Models;
using TaskManagerLE.Models.Enums;
using TaskManagerLE.Services;

namespace TaskManagerLE.Controllers;

[Authorize]
public class ProjectController(
    ProjectService projectService,
    IAuthorizationService authorizationService) : ItemControllerBase(authorizationService)
{
    [HttpGet]
    public async Task<IActionResult> Index() =>
        View(await projectService.GetProjectCardsAsync(User.GetUserId(), User.IsAdmin()));

    [HttpGet]
    public async Task<IActionResult> Detail(int? projectId)
    {
        if (projectId is not { } id)
            return NotFound();

        // Two loads on purpose: the authorization handler needs the ProjectItem entity, while the page
        // gets a read-only projection (ProjectDetailViewModel) built by the service.
        ProjectItem? projectItem = await LoadAuthorizedAsync(projectService.GetProjectAsync(id));
        if (projectItem is null)
            return NotFound();

        ProjectDetailViewModel? project = await projectService.GetProjectDetailAsync(id);
        if (project is null)
            return NotFound();

        ViewData["AvailableProjects"] = await projectService.GetProjectCardsAsync(User.GetUserId(), User.IsAdmin());

        return View(project);
    }

    // The create and edit modals are sent with fetch (see submitModalForm in site.js), so the modal stays open.
    // ValidationProblem() answers with 400 and { errors: { "Name": ["..."] }, ... } (the standard
    // ProblemDetails format), which site.js shows under each field.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProjectItemCreateViewModel model)
    {
        if (!ModelState.IsValid)
            return ValidationProblem();

        await projectService.AddProjectAsync(model, User.GetUserId());

        // TempData is saved with any response, so the toast shows after site.js reloads the page.
        this.ShowToast(new ToastMessage(ToastKind.Success, "Project created",
            $"{model.Name} was added."));
        return Ok();
    }

    // Sent with fetch, like Create: errors go back as JSON and on success site.js reloads the page
    // the modal is on.
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(ProjectItemUpdateViewModel model)
    {
        ProjectItem? projectItem = await LoadAuthorizedAsync(projectService.GetProjectAsync(model.Id));
        if (projectItem is null)
            return NotFound();

        if (!ModelState.IsValid)
            return ValidationProblem();

        await projectService.UpdateProjectAsync(projectItem, model);
        this.ShowToast(new ToastMessage(ToastKind.Success, "Project saved", $"{projectItem.Name} was updated."));
        return Ok();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int? projectId, string? returnUrl)
    {
        if (projectId is not { } id)
            return NotFound();

        ProjectItem? projectItem = await LoadAuthorizedAsync(projectService.GetProjectWithTasksAsync(id));
        if (projectItem is null)
            return NotFound();

        await projectService.DeleteProjectAsync(projectItem, deletedByUserId: User.GetUserId());

        // Back to the page the delete came from, and Undo returns there too (same as TaskController.Delete).
        // The Detail page sends no returnUrl: that project's page is gone now, so it falls back to Index.
        string backUrl = this.LocalUrlOr(returnUrl, Url.Action(nameof(Index))!);

        this.ShowToast(new ToastMessage(ToastKind.Info, "Project moved to Trash",
            $"{projectItem.Name} and its tasks can be restored from the Trash.",
            ActionLabel: "Undo",
            ActionUrl: Url.Action(nameof(Restore), new { projectId = id, returnUrl = backUrl })));
        return LocalRedirect(backUrl);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(int? projectId, string? returnUrl)
    {
        if (projectId is not { } id)
            return NotFound();

        ProjectItem? projectItem = await LoadAuthorizedAsync(projectService.GetDeletedProjectWithDeletedTasksAsync(id));
        if (projectItem is null)
            return NotFound();

        await projectService.RestoreProjectAsync(projectItem);
        this.ShowToast(new ToastMessage(ToastKind.Success, "Project restored",
            $"{projectItem.Name} and its tasks are back."));

        // Undo from a toast sends the user back where they were.
        return this.RedirectToLocal(returnUrl, RedirectToAction(nameof(TrashController.Index), "Trash"));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Purge(int? projectId, string? returnUrl)
    {
        if (projectId is not { } id)
            return NotFound();

        ProjectItem? projectItem = await LoadAuthorizedAsync(projectService.GetDeletedProjectWithAllTasksAsync(id));
        if (projectItem is null)
            return NotFound();

        await projectService.PurgeProjectAsync(projectItem);

        // No Undo: the rows are gone from the database.
        this.ShowToast(new ToastMessage(ToastKind.Info, "Project deleted",
            $"{projectItem.Name} and its tasks were permanently deleted."));

        // The Trash page sends a returnUrl.
        return this.RedirectToLocal(returnUrl, RedirectToAction(nameof(TrashController.Index), "Trash"));
    }
}
