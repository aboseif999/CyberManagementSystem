using CyberManagementSystem.Helpers;
using CyberManagementSystem.Models;
using CyberManagementSystem.Models.ViewModels;
using CyberManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberManagementSystem.Controllers;

/// <summary>Staff session screens: start (UC-01), pause / resume / close / move (FR-09..FR-13).</summary>
[Authorize(Policy = AccessControl.StaffPolicy)]
public class SessionsController : BaseController
{
    private readonly SessionService _sessions;
    private readonly DeviceService _devices;
    private readonly PricingService _plans;
    private readonly UserService _users;
    private readonly BillingService _billing;
    private readonly IClock _clock;

    public SessionsController(SessionService sessions, DeviceService devices, PricingService plans,
        UserService users, BillingService billing, IClock clock)
    {
        _sessions = sessions; _devices = devices; _plans = plans; _users = users; _billing = billing; _clock = clock;
    }

    // ---------- UC-01 Start Session ----------

    /// <summary>Steps 1-4 of UC-01: see which devices are free, pick one, enter the customer, choose the plan.</summary>
    [HttpGet]
    public async Task<IActionResult> Start(int deviceId = 0, string? customer = null)
        => View(await BuildStartAsync(new StartSessionViewModel { DeviceId = deviceId, CustomerQuery = customer ?? "" }));

    [HttpPost]
    public async Task<IActionResult> Start(StartSessionViewModel vm)
    {
        // Step 3: customer ID or name (or e-mail).
        var matches = await _users.FindCustomersAsync(vm.CustomerQuery ?? "");
        if (matches.Count == 0)
        {
            // Alternative flow: customer not registered -> register a member, then continue.
            TempData["Error"] = "Customer not found. Register the new member, then start the session.";
            return RedirectToAction("Register", "Members", new { name = vm.CustomerQuery, returnToStart = true, deviceId = vm.DeviceId });
        }
        if (matches.Count > 1)
        {
            // An exact numeric ID is always unique; otherwise ask for something more specific.
            TempData["Error"] = "Several members match: " + string.Join(", ", matches.Take(5).Select(m => $"#{m.UserId} {m.Name}")) + ". Enter the member ID.";
            return View(await BuildStartAsync(vm));
        }

        Session? started = null;
        var ok = await TryAsync(async () => started = await _sessions.StartAsync(CurrentUserId, matches[0].UserId, vm.DeviceId, vm.PlanId, vm.Minutes),
            $"Session started for {matches[0].Name}.");
        // Alternative flow: device busy -> show the page again so staff can pick another device.
        return ok ? RedirectToAction("Index", "Dashboard") : View(await BuildStartAsync(vm));
    }

    private async Task<StartSessionViewModel> BuildStartAsync(StartSessionViewModel vm)
    {
        vm.AllDevices = await _devices.GetAllAsync();
        vm.Plans = await _plans.GetAllAsync();
        if (vm.PlanId == 0 && vm.Plans.Count > 0) vm.PlanId = vm.Plans[0].PlanId;
        return vm;
    }

    // ---------- Pause / resume / close / move ----------

    [HttpPost]
    public async Task<IActionResult> Pause(int id)
    { await TryAsync(() => _sessions.PauseAsync(id, CurrentUserId), "Session paused."); return RedirectToAction("Index", "Dashboard"); }

    [HttpPost]
    public async Task<IActionResult> Resume(int id)
    { await TryAsync(() => _sessions.ResumeAsync(id, CurrentUserId), "Session resumed."); return RedirectToAction("Index", "Dashboard"); }

    /// <summary>FR-12: close the session, then go straight to the payment screen with the bill.</summary>
    [HttpPost]
    public async Task<IActionResult> Close(int id)
    {
        var ok = await TryAsync(() => _sessions.CloseAsync(id, CurrentUserId), "Session closed. Take the payment.");
        return ok ? RedirectToAction("Pay", "Payments", new { id }) : RedirectToAction("Index", "Dashboard");
    }

    [HttpGet]
    public async Task<IActionResult> Move(int id)
    {
        var s = await _sessions.GetWithDetailsAsync(id);
        if (s == null || s.Status == SessionStatus.Closed) return NotFound();
        ViewBag.Targets = await _devices.GetAvailableAsync();
        return View(s);
    }

    [HttpPost]
    public async Task<IActionResult> Move(int id, int newDeviceId)
    {
        var ok = await TryAsync(() => _sessions.MoveAsync(id, newDeviceId, CurrentUserId), "Session moved.");
        return ok ? RedirectToAction("Index", "Dashboard") : RedirectToAction(nameof(Move), new { id });
    }

    /// <summary>Details with the current bill.</summary>
    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var s = await _sessions.GetWithDetailsAsync(id);
        if (s == null) return NotFound();
        ViewBag.Bill = _billing.Calculate(s, _clock.UtcNow);
        return View(s);
    }
}
