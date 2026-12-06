using System.Security.Claims;
using CyberManagementSystem.Models;
using CyberManagementSystem.Models.ViewModels;
using CyberManagementSystem.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberManagementSystem.Controllers;

/// <summary>Login / logout (FR-01) and sending each role to its own home page (FR-02).</summary>
public class AccountController : BaseController
{
    private readonly AuthService _auth;
    private readonly IAuditService _audit;
    public AccountController(AuthService auth, IAuditService audit) { _auth = auth; _audit = audit; }

    /// <summary>"/" : send the user to the right place for their role.</summary>
    [HttpGet]
    public IActionResult Index()
    {
        if (User.IsInRole(nameof(UserRole.Customer))) return RedirectToAction("Index", "Portal");
        if (User.IsInRole(nameof(UserRole.Admin)) || User.IsInRole(nameof(UserRole.Staff))) return RedirectToAction("Index", "Dashboard");
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous, HttpGet]
    public IActionResult Login() => View(new LoginViewModel());

    [AllowAnonymous, HttpPost]
    public async Task<IActionResult> Login(LoginViewModel vm)
    {
        if (!ModelState.IsValid) return View(vm);
        var user = await _auth.AuthenticateAsync(vm.Login, vm.Password);
        if (user is null)
        {
            ModelState.AddModelError("", "Wrong ID / e-mail or password.");
            return View(vm);
        }

        // The cookie holds the user id, name and role; the role drives the policies (FR-02).
        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.UserId.ToString()),
            new(ClaimTypes.Name, user.Name),
            new(ClaimTypes.Role, user.Role.ToString())
        };
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, "Cookies"));
        await HttpContext.SignInAsync("Cookies", principal);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> Logout()
    {
        _audit.Log("LOGOUT", CurrentUserId, "");
        await HttpContext.SignOutAsync("Cookies");
        return RedirectToAction(nameof(Login));
    }

    [AllowAnonymous]
    public IActionResult AccessDenied() => View();

    [AllowAnonymous]
    public IActionResult Error() => View();
}
