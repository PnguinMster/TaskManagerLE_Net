using System.Security.Claims;

namespace TaskManagerLE.Authorization;

public static class ClaimsPrincipalExtensions
{
    // Admins see every user's items; one name for that check instead of repeating the role string everywhere.
    public static bool IsAdmin(this ClaimsPrincipal user) => user.IsInRole(Roles.Admin);

    // For [Authorize] actions: a signed-in user always has this claim (it's the one UserManager.GetUserId
    // reads), so a missing one is a bug, not a state to handle. Pages open to anonymous visitors should
    // keep using UserManager.GetUserId, which returns null instead.
    public static string GetUserId(this ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("The signed-in user has no NameIdentifier claim.");
}
