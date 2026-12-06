using CyberManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace CyberManagementSystem.Data;

/// <summary>
/// EF Core context = the data-access (repository) layer. One DbSet per ERD table (8 tables).
/// Column names / keys / relations follow the ERD in the Class+ERD document.
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Device> Devices => Set<Device>();
    public DbSet<Session> Sessions => Set<Session>();
    public DbSet<PricingPlan> PricingPlans => Set<PricingPlan>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<MaintenanceLog> MaintenanceLogs => Set<MaintenanceLog>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        // Table names in snake_case like the ERD.
        b.Entity<User>().ToTable("user");
        b.Entity<Device>().ToTable("device");
        b.Entity<Session>().ToTable("session");
        b.Entity<PricingPlan>().ToTable("pricing_plan");
        b.Entity<Product>().ToTable("product");
        b.Entity<OrderItem>().ToTable("order_item");
        b.Entity<Payment>().ToTable("payment");
        b.Entity<MaintenanceLog>().ToTable("maintenance_log");

        // Enums are stored as text (ERD says ENUM).
        b.Entity<User>().Property(u => u.Role).HasConversion<string>().HasMaxLength(20);
        b.Entity<Device>().Property(d => d.Type).HasConversion<string>().HasMaxLength(20);
        b.Entity<Device>().Property(d => d.Status).HasConversion<string>().HasMaxLength(20);
        b.Entity<Session>().Property(s => s.Status).HasConversion<string>().HasMaxLength(20);
        b.Entity<Payment>().Property(p => p.Method).HasConversion<string>().HasMaxLength(20);

        // LogDate is a plain DATE: no time-zone conversion, otherwise the day could shift.
        b.Entity<MaintenanceLog>().Property(m => m.LogDate).HasConversion(
            v => v.Date, v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified));

        // Unique login e-mail.
        b.Entity<User>().HasIndex(u => u.Email).IsUnique();

        // USER places / runs SESSION: two FKs to the same table, so we name them explicitly.
        b.Entity<Session>().HasOne(s => s.Customer).WithMany(u => u.SessionsAsCustomer)
            .HasForeignKey(s => s.CustomerId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Session>().HasOne(s => s.Staff).WithMany(u => u.SessionsAsStaff)
            .HasForeignKey(s => s.StaffId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Session>().HasOne(s => s.Device).WithMany(d => d.Sessions)
            .HasForeignKey(s => s.DeviceId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<Session>().HasOne(s => s.Plan).WithMany(p => p.Sessions)
            .HasForeignKey(s => s.PlanId).OnDelete(DeleteBehavior.Restrict);

        // SESSION is settled by PAYMENT: 1 : 0..1, payment.session_id is UNIQUE.
        b.Entity<Payment>().HasIndex(p => p.SessionId).IsUnique();
        b.Entity<Session>().HasOne(s => s.Payment).WithOne(p => p.Session)
            .HasForeignKey<Payment>(p => p.SessionId).OnDelete(DeleteBehavior.Cascade);

        b.Entity<OrderItem>().HasOne(o => o.Session).WithMany(s => s.OrderItems)
            .HasForeignKey(o => o.SessionId).OnDelete(DeleteBehavior.Cascade);
        b.Entity<OrderItem>().HasOne(o => o.Product).WithMany()
            .HasForeignKey(o => o.ProductId).OnDelete(DeleteBehavior.Restrict);
        b.Entity<MaintenanceLog>().HasOne(m => m.Device).WithMany(d => d.MaintenanceLogs)
            .HasForeignKey(m => m.DeviceId).OnDelete(DeleteBehavior.Cascade);

        // Indexes that keep the hot queries (dashboard, active session lookups) well under 1 second.
        b.Entity<Session>().HasIndex(s => new { s.DeviceId, s.Status });
        b.Entity<Session>().HasIndex(s => new { s.CustomerId, s.Status });
        b.Entity<Payment>().HasIndex(p => p.PaidAt);

        // Money columns: fixed precision like the ERD (SQLite stores them as text, no data loss).
        b.Entity<PricingPlan>().Property(p => p.PricePerHour).HasPrecision(8, 2);
        b.Entity<Product>().Property(p => p.Price).HasPrecision(8, 2);
        b.Entity<OrderItem>().Property(o => o.UnitPrice).HasPrecision(8, 2);
        b.Entity<Payment>().Property(p => p.Total).HasPrecision(10, 2);
        b.Entity<Payment>().Property(p => p.Discount).HasPrecision(10, 2);
    }

    /// <summary>All DateTime values are stored as UTC and read back flagged as UTC.</summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder cb)
    {
        cb.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        cb.Properties<DateTime?>().HaveConversion<NullableUtcDateTimeConverter>();
    }
}

public class UtcDateTimeConverter : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>
{
    public UtcDateTimeConverter() : base(v => v.ToUniversalTime(), v => DateTime.SpecifyKind(v, DateTimeKind.Utc)) { }
}
public class NullableUtcDateTimeConverter : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime?, DateTime?>
{
    public NullableUtcDateTimeConverter() : base(
        v => v.HasValue ? v.Value.ToUniversalTime() : v,
        v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v) { }
}
