using CyberManagementSystem.Helpers;
using CyberManagementSystem.Models;
using CyberManagementSystem.Models.ViewModels;
using CyberManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberManagementSystem.Controllers;

/// <summary>Staff home: live device dashboard (FR-05), status changes (FR-06) and customer requests (FR-16, FR-18).</summary>
[Authorize(Policy = AccessControl.StaffPolicy)]
public class DashboardController : BaseController
{
    private readonly DeviceService _devices;
    private readonly SessionService _sessions;
    private readonly BillingService _billing;
    private readonly PosService _pos;
    private readonly RequestQueueService _requests;
    private readonly IClock _clock;

    public DashboardController(DeviceService devices, SessionService sessions, BillingService billing,
        PosService pos, RequestQueueService requests, IClock clock)
    {
        _devices = devices; _sessions = sessions; _billing = billing; _pos = pos; _requests = requests; _clock = clock;
    }

    public IActionResult Index() => View();

    /// <summary>
    /// The page calls this every 5 seconds (JavaScript fetch) and swaps the HTML: this is the "auto-refresh".
    /// Returns only a partial view with the device tiles.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> Live() => PartialView("_Live", await BuildAsync());

    private async Task<DashboardViewModel> BuildAsync()
    {
        var now = _clock.UtcNow;
        var devices = await _devices.GetAllAsync();
        var open = await _sessions.GetOpenSessionsAsync();

        var vm = new DashboardViewModel();
        foreach (var d in devices)
        {
            var card = new DeviceCard { Device = d };
            var s = open.FirstOrDefault(x => x.DeviceId == d.DeviceId);
            if (s != null)
            {
                card.Session = s;
                card.CurrentBill = _billing.Calculate(s, now).Subtotal;
                card.Remaining = _billing.GetRemaining(s, now);
                card.Elapsed = TimeSpan.FromSeconds(_billing.GetBilledSeconds(s, now));
                card.TimeUp = _billing.IsTimeUp(s, now);
            }
            vm.Cards.Add(card);
        }
        foreach (var s in await _sessions.GetUnpaidClosedAsync())
            vm.AwaitingPayment.Add((s, _billing.Calculate(s, now).Subtotal));
        vm.ItemRequests = _requests.PendingItems();
        vm.SupportRequests = _requests.PendingSupport();
        return vm;
    }

    /// <summary>FR-06: Available / Busy / Maintenance.</summary>
    [HttpPost]
    public async Task<IActionResult> ChangeStatus(int deviceId, DeviceStatus status)
    {
        await TryAsync(() => _devices.ChangeStatusAsync(deviceId, status, CurrentUserId), "Device status updated.");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>Staff approves a customer's item request: it becomes a normal POS sale on the session.</summary>
    [HttpPost]
    public async Task<IActionResult> ApproveItem(int id)
    {
        var r = _requests.PendingItems().FirstOrDefault(x => x.Id == id);
        if (r != null)
        {
            // Only remove the request from the queue if the sale really worked (e.g. enough stock).
            var ok = await TryAsync(() => _pos.AddItemAsync(r.SessionId, r.ProductId, r.Quantity, CurrentUserId),
                $"Added {r.Quantity} x {r.ProductName} for {r.CustomerName}.");
            if (ok) _requests.TakeItem(id);
        }
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public IActionResult RejectItem(int id) { _requests.TakeItem(id); TempData["Success"] = "Request removed."; return RedirectToAction(nameof(Index)); }

    [HttpPost]
    public IActionResult ResolveSupport(int id) { _requests.ResolveSupport(id); TempData["Success"] = "Support request marked as done."; return RedirectToAction(nameof(Index)); }
}
