using CyberManagementSystem.Data;
using CyberManagementSystem.Helpers;
using CyberManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace CyberManagementSystem.Services;

/// <summary>FR-01: login with a unique ID (user_id, or e-mail) and password.</summary>
public class AuthService
{
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;
    public AuthService(AppDbContext db, IAuditService audit) { _db = db; _audit = audit; }

    /// <summary>Returns the user when the credentials are right, otherwise null.</summary>
    public async Task<User?> AuthenticateAsync(string login, string password)
    {
        login = (login ?? "").Trim();
        User? user = int.TryParse(login, out var id)
            ? await _db.Users.FirstOrDefaultAsync(u => u.UserId == id)
            : await _db.Users.FirstOrDefaultAsync(u => u.Email == login);

        if (user is null || !PasswordHasher.Verify(password ?? "", user.PasswordHash))
        {
            _audit.Log("LOGIN_FAILED", user?.UserId, $"login={login}");
            return null;
        }
        _audit.Log("LOGIN", user.UserId, $"role={user.Role}");
        return user;
    }
}
