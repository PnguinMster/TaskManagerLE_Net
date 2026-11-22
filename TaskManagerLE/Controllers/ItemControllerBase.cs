using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TaskManagerLE.Authorization;
using TaskManagerLE.Models;

namespace TaskManagerLE.Controllers;

public abstract class ItemControllerBase(IAuthorizationService authorizationService) : Controller
{
    // Actions take ids as plain int: a missing or non-numeric id binds as 0, no row has id 0, so the
    // load returns null and the action answers NotFound, the same as for someone else's item.

    protected Task<ProjectItem?> LoadAuthorizedAsync(Task<ProjectItem?> loadItem) =>
        LoadAuthorizedAsync(loadItem, static project => project);

    protected async Task<T?> LoadAuthorizedAsync<T>(Task<T?> loadItem, Func<T, ProjectItem> getProject)
        where T : class
    {
        T? item = await loadItem;
        if (item is null)
            return null;

        AuthorizationResult authResult = await authorizationService.AuthorizeAsync(User, getProject(item), Policies.ProjectOwner);
        return authResult.Succeeded ? item : null;
    }
}
