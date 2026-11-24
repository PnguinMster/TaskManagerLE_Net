using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using TaskManagerLE.Models;
using TaskManagerLE.Services;
using TaskManagerLE.ViewModels;

namespace TaskManagerLE.Controllers;

public class HomeController(DashboardService dashboardService, UserManager<ApplicationUser> userManager) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        string? userId = userManager.GetUserId(User);

        if (userId is null)
            return View(new DashboardViewModel());

        DashboardViewModel model = await dashboardService.GetDashboardAsync(userId);
        return View(model);
    }

    [HttpGet]
    public IActionResult Privacy() => View();

    // UseStatusCodePagesWithReExecute (Program.cs) sends every empty error response here with its code.
    // The status is kept as it was (a 400 stays a 400), and only a real 404 gets the "Page not found" page.
    public IActionResult Status(int code)
    {
        // Opened directly (not via the middleware), there's no error to show; treat it as a missing page.
        if (code < 400 || code > 599)
            code = StatusCodes.Status404NotFound;

        Response.StatusCode = code;

        // When UseStatusCodePagesWithReExecute sends us here, this feature holds the URL the user actually asked for.
        ViewData["OriginalPath"] = HttpContext.Features.Get<IStatusCodeReExecuteFeature>()?.OriginalPath;

        if (code == StatusCodes.Status404NotFound)
            return View("PageNotFound");

        ViewData["StatusCode"] = code;
        return View("StatusError");
    }

    // Never cache an error response, or users could keep seeing it after the problem is fixed.
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        // The trace id also appears in the logs, so a user can quote it and you can find the exception.
        ViewData["Reference"] = Activity.Current?.TraceId.ToString() ?? HttpContext.TraceIdentifier;

        // The page that threw, so "Try again" can go back to it. The feature's Path is only the path, but this
        // app's ids travel in the query string (/Project/Detail?projectId=5), so add that back: without it,
        // "Try again" would open /Project/Detail with no project and land on the 404 page. The exception
        // handler only swaps Request.Path for /Home/Error, so Request.QueryString is still the failed request's.
        string? failedPath = HttpContext.Features.Get<IExceptionHandlerPathFeature>()?.Path;
        ViewData["FailedUrl"] = failedPath is null ? null : $"{failedPath}{Request.QueryString}";

        // The exception handler re-runs with the original method, so POST here means a form submit failed.
        ViewData["FailedOnPost"] = HttpMethods.IsPost(Request.Method);
        return View();
    }
}
