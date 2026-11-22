using TaskManagerLE.Models;

namespace TaskManagerLE.Extensions;

// The one place for the "admins see everything, users see their own" rule on list queries.
// These only add a Where, so EF still turns the whole query into SQL.
// Single items loaded by id are checked by the ProjectOwner policy instead (LoadAuthorizedAsync).
public static class OwnershipQueryExtensions
{
    public static IQueryable<ProjectItem> VisibleTo(this IQueryable<ProjectItem> query, string userId, bool isAdmin) =>
        isAdmin ? query : query.Where(p => p.OwnerId == userId);

    // Tasks have no owner of their own: ownership comes from the parent project.
    public static IQueryable<TaskItem> VisibleTo(this IQueryable<TaskItem> query, string userId, bool isAdmin) =>
        isAdmin ? query : query.Where(t => t.Project.OwnerId == userId);
}
