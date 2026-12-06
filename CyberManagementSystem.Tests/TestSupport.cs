using CyberManagementSystem.Data;
using CyberManagementSystem.Helpers;
using CyberManagementSystem.Models;
using CyberManagementSystem.Services;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CyberManagementSystem.Tests;

/// <summary>Clock that only moves when the test says so, so billing tests are exact to the second.</summary>
public class FakeClock : IClock
{
    public DateTime UtcNow { get; set; } = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
    public void Advance(TimeSpan t) => UtcNow += t;
}

/// <summary>Audit stub: remembers the actions so tests can check that auditing happens.</summary>
public class FakeAudit : IAuditService
{
    public List<string> Actions { get; } = new();
    public void Log(string action, int? userId, string details) => Actions.Add(action);
}

/// <summary>
/// A fresh in-memory SQLite database per test class instance, with a tiny data set:
/// admin(1), staff(2), customers(3,4), devices PC-01..PC-03, plan Regular 20/h, products Cola 20 / Water 10.
/// </summary>
public class TestEnv : IDisposable
{
    private readonly SqliteConnection _conn;
    public AppDbContext Db { get; }
    public FakeClock Clock { get; } = new();
    public FakeAudit Audit { get; } = new();
    public BillingService Billing { get; } = new();
    public SessionService Sessions { get; }
    public PaymentService Payments { get; }
    public PosService Pos { get; }

    public TestEnv()
    {
        _conn = new SqliteConnection("DataSource=:memory:");
        _conn.Open();                                       // in-memory DB lives as long as the connection
        Db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        Db.Database.EnsureCreated();

        Db.Users.AddRange(
            new User { UserId = 1, Name = "Admin", Email = "a@t.com", Role = UserRole.Admin, PasswordHash = PasswordHasher.Hash("pw1234") },
            new User { UserId = 2, Name = "Staff", Email = "s@t.com", Role = UserRole.Staff, PasswordHash = PasswordHasher.Hash("pw1234") },
            new User { UserId = 3, Name = "Cust One", Email = "c1@t.com", Role = UserRole.Customer, LoyaltyPoints = 100, PasswordHash = PasswordHasher.Hash("pw1234") },
            new User { UserId = 4, Name = "Cust Two", Email = "c2@t.com", Role = UserRole.Customer, LoyaltyPoints = 0, PasswordHash = PasswordHasher.Hash("pw1234") });
        Db.Devices.AddRange(
            new Device { DeviceId = 1, Name = "PC-01", Type = DeviceType.PC },
            new Device { DeviceId = 2, Name = "PC-02", Type = DeviceType.PC },
            new Device { DeviceId = 3, Name = "PC-03", Type = DeviceType.PC });
        Db.PricingPlans.Add(new PricingPlan { PlanId = 1, Name = "Regular", PricePerHour = 20m });
        Db.Products.AddRange(new Product { ProductId = 1, Name = "Cola", Price = 20m, Stock = 5 },
                             new Product { ProductId = 2, Name = "Water", Price = 10m, Stock = 100 });
        Db.SaveChanges();

        Sessions = new SessionService(Db, Clock, Audit);
        Payments = new PaymentService(Db, Billing, Clock, Audit);
        Pos = new PosService(Db, Audit);
    }

    public void Dispose() { Db.Dispose(); _conn.Dispose(); }
}
