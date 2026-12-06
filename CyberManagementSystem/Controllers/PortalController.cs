using CyberManagementSystem.Helpers;
using CyberManagementSystem.Models;
using CyberManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberManagementSystem.Controllers;

/// <summary>
/// Customer self-service screen on the customer's PC (FR-15..FR-18, FR-14).
/// The page counts down in JavaScript, and asks Status() every few seconds so the server stays the
/// source of truth (pause, move, close by staff). When time is up a full-screen overlay "locks the PC".
/// </summary>
[Authorize(Policy = AccessControl.CustomerPolicy)]
public class PortalController : BaseController
{
    private readonly SessionService _sessions;
    private readonly BillingService _billing;
    private readonly PosService _pos;
    private readonly RequestQueueService _requests;
    private readonly UserService _users;
    private readonly IClock _clock;

    public PortalController(SessionService sessions, BillingService billing, PosService pos,
        RequestQueueService requests, UserService users, IClock clock)
    { _sessions = sessions; _billing = billing; _pos = pos; _requests = requests; _users = users; _clock = clock; }

    public async Task<IActionResult> Index()
    {
        ViewBag.Products = await _pos.GetProductsAsync();
        ViewBag.Me = await _users.GetAsync(CurrentUserId);
        return View();
    }

    /// <summary>JSON used by the page: remaining time (FR-15, FR-17), current bill (FR-17) and lock state (FR-14).</summary>
    [HttpGet]
    public async Task<IActionResult> Status()
    {
        var now = _clock.UtcNow;
        var s = await _sessions.GetOpenForCustomerAsync(CurrentUserId);
        if (s == null)
            return Json(new { hasSession = false, locked = true, message = "No active session. Please see the front desk." });

        var bill = _billing.Calculate(s, now);
        var remaining = _billing.GetRemaining(s, now);
        return Json(new
        {
            hasSession = true,
            device = s.Device!.Name,
            plan = s.Plan!.Name,
            pricePerHour = s.Plan.PricePerHour,
            status = s.Status.ToString(),
            paused = s.Status == SessionStatus.Paused,
            openEnded = remaining == null,
            remainingSeconds = remaining.HasValue ? (long)Math.Ceiling(remaining.Value.TotalSeconds) : (long?)null,
            elapsedSeconds = bill.BilledSeconds,
            timeCost = bill.TimeCost,
            itemsTotal = bill.ItemsTotal,
            total = bill.Subtotal,
            locked = _billing.IsTimeUp(s, now),                 // FR-14: tells the page to show the overlay
            items = s.OrderItems.Select(i => new { name = i.Product!.Name, qty = i.Quantity, subtotal = i.GetSubtotal() })
        });
    }

    /// <summary>FR-16: customer asks for a snack / drink. Staff approve it on the dashboard.</summary>
    [HttpPost]
    public async Task<IActionResult> RequestItem(int productId, int quantity)
    {
        var s = await _sessions.GetOpenForCustomerAsync(CurrentUserId);
        var product = (await _pos.GetProductsAsync()).FirstOrDefault(p => p.ProductId == productId);
        if (s == null || product == null || quantity < 1 || quantity > 20)
            TempData["Error"] = "Could not send the request.";
        else
        {
            _requests.AddItemRequest(s.SessionId, User.Identity!.Name!, s.Device!.Name, product.ProductId, product.Name, quantity);
            TempData["Success"] = $"Requested {quantity} x {product.Name}. Staff will bring it to you.";
        }
        return RedirectToAction(nameof(Index));
    }

    /// <summary>FR-18: technical support request.</summary>
    [HttpPost]
    public async Task<IActionResult> RequestSupport(string message)
    {
        var s = await _sessions.GetOpenForCustomerAsync(CurrentUserId);
        if (string.IsNullOrWhiteSpace(message)) { TempData["Error"] = "Please describe the problem."; return RedirectToAction(nameof(Index)); }
        _requests.AddSupportRequest(s?.SessionId, User.Identity!.Name!, s?.Device?.Name ?? "-", message.Trim());
        TempData["Success"] = "Support request sent. Staff are on the way.";
        return RedirectToAction(nameof(Index));
    }
}
