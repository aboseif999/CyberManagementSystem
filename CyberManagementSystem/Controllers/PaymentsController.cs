using CyberManagementSystem.Helpers;
using CyberManagementSystem.Models;
using CyberManagementSystem.Models.ViewModels;
using CyberManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberManagementSystem.Controllers;

/// <summary>Payment with loyalty redemption (FR-22, FR-23) and the printable receipt.</summary>
[Authorize(Policy = AccessControl.StaffPolicy)]
public class PaymentsController : BaseController
{
    private readonly PaymentService _payments;
    private readonly SessionService _sessions;
    private readonly BillingService _billing;
    private readonly IClock _clock;

    public PaymentsController(PaymentService payments, SessionService sessions, BillingService billing, IClock clock)
    { _payments = payments; _sessions = sessions; _billing = billing; _clock = clock; }

    /// <summary>Shows the bill and lets staff enter how many loyalty points to redeem (the discount updates on submit).</summary>
    [HttpGet]
    public async Task<IActionResult> Pay(int id, int points = 0)
    {
        try
        {
            var (session, quote) = await _payments.PreviewAsync(id, points);
            if (session.Payment != null) return RedirectToAction(nameof(Receipt), new { id });
            var max = _billing.MaxRedeemablePoints(quote.Bill.Subtotal, session.Customer!.LoyaltyPoints);
            return View(new PayViewModel { Session = session, Quote = quote, PointsRequested = quote.PointsRedeemed, MaxPoints = max });
        }
        catch (BusinessRuleException ex) { TempData["Error"] = ex.Message; return RedirectToAction("Index", "Dashboard"); }
    }

    [HttpPost]
    public async Task<IActionResult> Pay(int id, PaymentMethod paymentMethod, int points)
    {
        var ok = await TryAsync(() => _payments.PayAsync(id, paymentMethod, points, CurrentUserId), "Payment recorded.");
        return ok ? RedirectToAction(nameof(Receipt), new { id }) : RedirectToAction(nameof(Pay), new { id, points });
    }

    /// <summary>Printable receipt (FR-22). The browser's Print button (or Ctrl+P) prints just the receipt.</summary>
    [HttpGet]
    public async Task<IActionResult> Receipt(int id)
    {
        var s = await _sessions.GetWithDetailsAsync(id);
        if (s?.Payment == null) return NotFound();
        return View(new ReceiptViewModel { Session = s, Bill = _billing.Calculate(s, _clock.UtcNow) });
    }
}
