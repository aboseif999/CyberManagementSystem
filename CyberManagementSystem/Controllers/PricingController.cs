using CyberManagementSystem.Helpers;
using CyberManagementSystem.Models;
using CyberManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberManagementSystem.Controllers;

/// <summary>FR-20: the admin configures pricing plans.</summary>
[Authorize(Policy = AccessControl.AdminPolicy)]
public class PricingController : BaseController
{
    private readonly PricingService _plans;
    public PricingController(PricingService plans) { _plans = plans; }

    public async Task<IActionResult> Index() => View(await _plans.GetAllAsync());

    [HttpGet] public IActionResult Create() => View("Form", new PricingPlan { PricePerHour = 20 });

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var p = await _plans.GetAsync(id);
        return p == null ? NotFound() : View("Form", p);
    }

    [HttpPost]
    public async Task<IActionResult> Save([Bind("PlanId,Name,PricePerHour")] PricingPlan plan)
    {
        if (!ModelState.IsValid) return View("Form", plan);
        var ok = await TryAsync(() => _plans.SaveAsync(plan, CurrentUserId), "Pricing plan saved.");
        return ok ? RedirectToAction(nameof(Index)) : View("Form", plan);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        await TryAsync(() => _plans.DeleteAsync(id, CurrentUserId), "Plan deleted.");
        return RedirectToAction(nameof(Index));
    }
}
