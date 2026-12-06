using CyberManagementSystem.Helpers;
using CyberManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace CyberManagementSystem.Data;

/// <summary>
/// Seed data required by the project brief: 1 admin, 2 staff, 5 customers (with loyalty points),
/// 10 devices, 3 pricing plans, 8 products. Runs only when the database is empty.
/// </summary>
public static class DbSeeder
{
    public static void Seed(AppDbContext db)
    {
        if (db.Users.Any()) return;

        // Passwords are hashed before they are stored (see README for the plain values to log in).
        db.Users.AddRange(
            new User { Name = "Admin Manager", Email = "admin@cyber.local", Role = UserRole.Admin, PasswordHash = PasswordHasher.Hash("Admin@123") },
            new User { Name = "Staff Ahmed", Email = "staff1@cyber.local", Role = UserRole.Staff, PasswordHash = PasswordHasher.Hash("Staff@123") },
            new User { Name = "Staff Sara", Email = "staff2@cyber.local", Role = UserRole.Staff, PasswordHash = PasswordHasher.Hash("Staff@123") },
            new User { Name = "Omar Hassan", Email = "omar@mail.com", Role = UserRole.Customer, LoyaltyPoints = 250, PasswordHash = PasswordHasher.Hash("Cust@123") },
            new User { Name = "Mona Ali", Email = "mona@mail.com", Role = UserRole.Customer, LoyaltyPoints = 120, PasswordHash = PasswordHasher.Hash("Cust@123") },
            new User { Name = "Youssef Adel", Email = "youssef@mail.com", Role = UserRole.Customer, LoyaltyPoints = 40, PasswordHash = PasswordHasher.Hash("Cust@123") },
            new User { Name = "Nour Khaled", Email = "nour@mail.com", Role = UserRole.Customer, LoyaltyPoints = 500, PasswordHash = PasswordHasher.Hash("Cust@123") },
            new User { Name = "Karim Samir", Email = "karim@mail.com", Role = UserRole.Customer, LoyaltyPoints = 0, PasswordHash = PasswordHasher.Hash("Cust@123") });

        for (var i = 1; i <= 7; i++) db.Devices.Add(new Device { Name = $"PC-{i:00}", Type = DeviceType.PC });
        for (var i = 1; i <= 3; i++) db.Devices.Add(new Device { Name = $"PS5-{i:00}", Type = DeviceType.Console });

        db.PricingPlans.AddRange(
            new PricingPlan { Name = "Regular", PricePerHour = 20m },
            new PricingPlan { Name = "VIP", PricePerHour = 35m },
            new PricingPlan { Name = "Gaming", PricePerHour = 50m });

        db.Products.AddRange(
            new Product { Name = "Water", Price = 10m, Stock = 100 },
            new Product { Name = "Cola", Price = 20m, Stock = 60 },
            new Product { Name = "Energy Drink", Price = 35m, Stock = 40 },
            new Product { Name = "Coffee", Price = 25m, Stock = 50 },
            new Product { Name = "Tea", Price = 15m, Stock = 50 },
            new Product { Name = "Chips", Price = 15m, Stock = 80 },
            new Product { Name = "Chocolate Bar", Price = 20m, Stock = 70 },
            new Product { Name = "Sandwich", Price = 40m, Stock = 30 });

        db.SaveChanges();

        // One example maintenance entry so the hardware screens are not empty.
        var pc7 = db.Devices.First(d => d.Name == "PC-07");
        db.MaintenanceLogs.Add(new MaintenanceLog { DeviceId = pc7.DeviceId, LogDate = DateTime.Today.AddDays(-3), Notes = "Replaced keyboard and cleaned fans." });
        db.SaveChanges();
    }
}
