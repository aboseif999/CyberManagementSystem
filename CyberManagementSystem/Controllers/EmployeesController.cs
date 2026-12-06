using CyberManagementSystem.Helpers;
using CyberManagementSystem.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using CyberManagementSystem.Services;

namespace CyberManagementSystem.Controllers;

/// <summary>FR-03: the admin adds, edits and deletes employee accounts.</summary>
[Authorize(Policy = AccessControl.AdminPolicy)]
public class EmployeesController : BaseController
{
    private readonly UserService _users;
    public EmployeesController(UserService users) { _users = users; }

    public async Task<IActionResult> Index() => View(await _users.GetEmployeesAsync());

    [HttpGet]
    public IActionResult Create() => View("Form", new User { Role = UserRole.Staff });

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var u = await _users.GetAsync(id);
        return u == null || u.Role == UserRole.Customer ? NotFound() : View("Form", u);
    }

    [HttpPost]
    public async Task<IActionResult> Save([Bind("UserId,Name,Email,Role")] User user, string? newPassword)
    {
        ModelState.Remove(nameof(Models.User.PasswordHash));
        if (!ModelState.IsValid) return View("Form", user);
        var ok = await TryAsync(() => _users.SaveEmployeeAsync(user, newPassword, CurrentUserId), "Employee saved.");
        return ok ? RedirectToAction(nameof(Index)) : View("Form", user);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        await TryAsync(() => _users.DeleteEmployeeAsync(id, CurrentUserId), "Employee deleted.");
        return RedirectToAction(nameof(Index));
    }
}
