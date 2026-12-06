using CyberManagementSystem.Helpers;
using CyberManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberManagementSystem.Controllers;

/// <summary>
/// FR-04: members and loyalty points. Staff can list and register members (needed by UC-01);
/// only the admin can edit points / delete.
/// </summary>
[Authorize(Policy = AccessControl.StaffPolicy)]
public class MembersController : BaseController
{
    private readonly UserService _users;
    public MembersController(UserService users) { _users = users; }

    public async Task<IActionResult> Index(string? search)
    {
        ViewBag.Search = search;
        return View(await _users.GetMembersAsync(search));
    }

    [HttpGet]
    public IActionResult Register(string? name, bool returnToStart = false, int deviceId = 0)
    {
        ViewBag.Name = name; ViewBag.ReturnToStart = returnToStart; ViewBag.DeviceId = deviceId;
        return View();
    }

    [HttpPost]
    public async Task<IActionResult> Register(string name, string email, string password, bool returnToStart, int deviceId)
    {
        Models.User? member = null;
        var ok = await TryAsync(async () => member = await _users.RegisterMemberAsync(name, email, password, CurrentUserId), "Member registered.");
        if (!ok) { ViewBag.Name = name; ViewBag.ReturnToStart = returnToStart; ViewBag.DeviceId = deviceId; return View(); }
        // Extension of UC-01: after registering, continue starting the session for this new member.
        return returnToStart
            ? RedirectToAction("Start", "Sessions", new { deviceId, customer = member!.UserId.ToString() })
            : RedirectToAction(nameof(Index));
    }

    [Authorize(Policy = AccessControl.AdminPolicy), HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var m = await _users.GetAsync(id);
        return m == null ? NotFound() : View(m);
    }

    [Authorize(Policy = AccessControl.AdminPolicy), HttpPost]
    public async Task<IActionResult> Edit(int id, string name, string email, int points, string? newPassword)
    {
        var ok = await TryAsync(() => _users.UpdateMemberAsync(id, name, email, points, newPassword, CurrentUserId), "Member updated.");
        return ok ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Edit), new { id });
    }

    [Authorize(Policy = AccessControl.AdminPolicy), HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        await TryAsync(() => _users.DeleteMemberAsync(id, CurrentUserId), "Member deleted.");
        return RedirectToAction(nameof(Index));
    }
}
