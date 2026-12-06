using System.Security.Claims;
using CyberManagementSystem.Helpers;
using Microsoft.AspNetCore.Mvc;

namespace CyberManagementSystem.Controllers;

/// <summary>Shared helpers: who is logged in, and one place that turns rule violations into friendly messages.</summary>
public abstract class BaseController : Controller
{
    protected int CurrentUserId => int.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>
    /// Runs a service call. If a business rule is broken (e.g. "device is busy") the message is shown
    /// to the user instead of crashing. Returns true when the call succeeded.
    /// </summary>
    protected async Task<bool> TryAsync(Func<Task> action, string? successMessage = null)
    {
        try
        {
            await action();
            if (successMessage != null) TempData["Success"] = successMessage;
            return true;
        }
        catch (BusinessRuleException ex)
        {
            TempData["Error"] = ex.Message;
            return false;
        }
    }
}
