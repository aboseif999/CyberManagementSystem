using CyberManagementSystem.Helpers;
using CyberManagementSystem.Models.ViewModels;
using CyberManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberManagementSystem.Controllers;

/// <summary>Point of Sale (FR-21): sell snacks and drinks onto a customer's session bill.</summary>
[Authorize(Policy = AccessControl.StaffPolicy)]
public class PosController : BaseController
{
    private readonly PosService _pos;
    private readonly SessionService _sessions;
    private readonly BillingService _billing;
    private readonly IClock _clock;

    public PosController(PosService pos, SessionService sessions, BillingService billing, IClock clock)
    { _pos = pos; _sessions = sessions; _billing = billing; _clock = clock; }

    [HttpGet]
    public async Task<IActionResult> Index(int? sessionId)
    {
        var vm = new PosViewModel { Products = await _pos.GetProductsAsync() };
        vm.Sessions = (await _sessions.GetOpenSessionsAsync()).Concat(await _sessions.GetUnpaidClosedAsync()).OrderBy(s => s.Device!.Name).ToList();
        if (sessionId.HasValue)
        {
            vm.Selected = await _sessions.GetWithDetailsAsync(sessionId.Value);
            if (vm.Selected != null) vm.Bill = _billing.Calculate(vm.Selected, _clock.UtcNow);
        }
        return View(vm);
    }

    [HttpPost]
    public async Task<IActionResult> Add(int sessionId, int productId, int quantity)
    {
        await TryAsync(() => _pos.AddItemAsync(sessionId, productId, quantity, CurrentUserId), "Item added to the bill.");
        return RedirectToAction(nameof(Index), new { sessionId });
    }

    [HttpPost]
    public async Task<IActionResult> Remove(int itemId, int sessionId)
    {
        await TryAsync(() => _pos.RemoveItemAsync(itemId, CurrentUserId), "Item removed.");
        return RedirectToAction(nameof(Index), new { sessionId });
    }
}
