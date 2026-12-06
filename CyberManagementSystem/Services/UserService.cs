using CyberManagementSystem.Data;
using CyberManagementSystem.Helpers;
using CyberManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace CyberManagementSystem.Services;

/// <summary>Employee accounts (FR-03) and members with loyalty points (FR-04).</summary>
public class UserService
{
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;
    public UserService(AppDbContext db, IAuditService audit) { _db = db; _audit = audit; }

    // ---------------- Employees (Admin + Staff accounts) ----------------

    public Task<List<User>> GetEmployeesAsync() =>
        _db.Users.Where(u => u.Role != UserRole.Customer).OrderBy(u => u.UserId).AsNoTracking().ToListAsync();

    public Task<User?> GetAsync(int id) => _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == id);

    /// <summary>Adds (UserId == 0) or edits an employee. Password is required for new accounts, optional when editing.</summary>
    public async Task SaveEmployeeAsync(User input, string? newPassword, int adminId)
    {
        if (input.Role == UserRole.Customer) throw new BusinessRuleException("Employees must be Admin or Staff.");
        await EnsureEmailFreeAsync(input.Email, input.UserId);

        if (input.UserId == 0)
        {
            if (string.IsNullOrWhiteSpace(newPassword) || newPassword.Length < 6)
                throw new BusinessRuleException("Password must be at least 6 characters.");
            input.PasswordHash = PasswordHasher.Hash(newPassword);
            input.LoyaltyPoints = 0;
            _db.Users.Add(input);
        }
        else
        {
            var u = await _db.Users.FindAsync(input.UserId) ?? throw new BusinessRuleException("Employee not found.");
            if (u.Role == UserRole.Customer) throw new BusinessRuleException("That account is a member, not an employee.");
            // Do not let the last admin lose the Admin role.
            if (u.Role == UserRole.Admin && input.Role != UserRole.Admin && await _db.Users.CountAsync(x => x.Role == UserRole.Admin) == 1)
                throw new BusinessRuleException("There must be at least one Admin.");
            u.Name = input.Name; u.Email = input.Email; u.Role = input.Role;
            if (!string.IsNullOrWhiteSpace(newPassword))
            {
                if (newPassword.Length < 6) throw new BusinessRuleException("Password must be at least 6 characters.");
                u.PasswordHash = PasswordHasher.Hash(newPassword);
            }
        }
        await _db.SaveChangesAsync();
        _audit.Log(input.UserId == 0 ? "EMPLOYEE_ADD" : "EMPLOYEE_EDIT", adminId, $"email={input.Email} role={input.Role}");
    }

    public async Task DeleteEmployeeAsync(int id, int adminId)
    {
        if (id == adminId) throw new BusinessRuleException("You cannot delete your own account.");
        var u = await _db.Users.FindAsync(id) ?? throw new BusinessRuleException("Employee not found.");
        if (u.Role == UserRole.Customer) throw new BusinessRuleException("That account is a member.");
        if (await _db.Sessions.AnyAsync(s => s.StaffId == id))
            throw new BusinessRuleException("This employee has opened sessions and cannot be deleted (history must stay).");
        _db.Users.Remove(u);
        await _db.SaveChangesAsync();
        _audit.Log("EMPLOYEE_DELETE", adminId, $"email={u.Email}");
    }

    // ---------------- Members (customers) ----------------

    public Task<List<User>> GetMembersAsync(string? search = null)
    {
        var q = _db.Users.Where(u => u.Role == UserRole.Customer);
        if (!string.IsNullOrWhiteSpace(search))
        {
            search = search.Trim();
            q = int.TryParse(search, out var id)
                ? q.Where(u => u.UserId == id)
                : q.Where(u => u.Name.Contains(search) || u.Email.Contains(search));
        }
        return q.OrderBy(u => u.Name).AsNoTracking().ToListAsync();
    }

    /// <summary>UC-01 step 3: staff enter the customer's ID or name.</summary>
    public Task<List<User>> FindCustomersAsync(string query) => GetMembersAsync(query);

    /// <summary>FR-04 / "Register New Member" extension of UC-01.</summary>
    public async Task<User> RegisterMemberAsync(string name, string email, string password, int staffId)
    {
        if (string.IsNullOrWhiteSpace(name)) throw new BusinessRuleException("Name is required.");
        if (string.IsNullOrWhiteSpace(password) || password.Length < 6) throw new BusinessRuleException("Password must be at least 6 characters.");
        await EnsureEmailFreeAsync(email, 0);
        var m = new User { Name = name.Trim(), Email = email.Trim(), Role = UserRole.Customer, LoyaltyPoints = 0, PasswordHash = PasswordHasher.Hash(password) };
        _db.Users.Add(m);
        await _db.SaveChangesAsync();
        _audit.Log("MEMBER_REGISTER", staffId, $"member={m.UserId} name={m.Name}");
        return m;
    }

    public async Task UpdateMemberAsync(int id, string name, string email, int points, string? newPassword, int userId)
    {
        var m = await _db.Users.FindAsync(id);
        if (m is null || m.Role != UserRole.Customer) throw new BusinessRuleException("Member not found.");
        if (points < 0) throw new BusinessRuleException("Points cannot be negative.");
        await EnsureEmailFreeAsync(email, id);
        var old = m.LoyaltyPoints;
        m.Name = name.Trim(); m.Email = email.Trim(); m.LoyaltyPoints = points;
        if (!string.IsNullOrWhiteSpace(newPassword)) m.PasswordHash = PasswordHasher.Hash(newPassword);
        await _db.SaveChangesAsync();
        _audit.Log("MEMBER_EDIT", userId, $"member={id} points {old}->{points}");
    }

    public async Task DeleteMemberAsync(int id, int userId)
    {
        var m = await _db.Users.FindAsync(id);
        if (m is null || m.Role != UserRole.Customer) throw new BusinessRuleException("Member not found.");
        if (await _db.Sessions.AnyAsync(s => s.CustomerId == id))
            throw new BusinessRuleException("This member has session history and cannot be deleted.");
        _db.Users.Remove(m);
        await _db.SaveChangesAsync();
        _audit.Log("MEMBER_DELETE", userId, $"member={id}");
    }

    private async Task EnsureEmailFreeAsync(string email, int exceptUserId)
    {
        if (string.IsNullOrWhiteSpace(email)) throw new BusinessRuleException("E-mail is required.");
        email = email.Trim();
        if (await _db.Users.AnyAsync(u => u.Email == email && u.UserId != exceptUserId))
            throw new BusinessRuleException("That e-mail is already used by another account.");
    }
}
