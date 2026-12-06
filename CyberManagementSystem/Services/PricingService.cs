using CyberManagementSystem.Data;
using CyberManagementSystem.Helpers;
using CyberManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace CyberManagementSystem.Services;

/// <summary>FR-20: the admin configures pricing plans (Regular, VIP, Gaming offers).</summary>
public class PricingService
{
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;
    public PricingService(AppDbContext db, IAuditService audit) { _db = db; _audit = audit; }

    public Task<List<PricingPlan>> GetAllAsync() => _db.PricingPlans.OrderBy(p => p.PlanId).AsNoTracking().ToListAsync();
    public Task<PricingPlan?> GetAsync(int id) => _db.PricingPlans.AsNoTracking().FirstOrDefaultAsync(p => p.PlanId == id);

    public async Task SaveAsync(PricingPlan input, int adminId)
    {
        if (input.PricePerHour <= 0) throw new BusinessRuleException("Price per hour must be greater than zero.");
        if (input.PlanId == 0) _db.PricingPlans.Add(input);
        else
        {
            var p = await _db.PricingPlans.FindAsync(input.PlanId) ?? throw new BusinessRuleException("Plan not found.");
            p.Name = input.Name; p.PricePerHour = input.PricePerHour;
        }
        await _db.SaveChangesAsync();
        _audit.Log(input.PlanId == 0 ? "PLAN_ADD" : "PLAN_EDIT", adminId, $"plan={input.Name} price={input.PricePerHour}");
    }

    public async Task DeleteAsync(int id, int adminId)
    {
        var p = await _db.PricingPlans.FindAsync(id) ?? throw new BusinessRuleException("Plan not found.");
        if (await _db.Sessions.AnyAsync(s => s.PlanId == id))
            throw new BusinessRuleException("This plan was used by sessions and cannot be deleted. Edit its price instead.");
        _db.PricingPlans.Remove(p);
        await _db.SaveChangesAsync();
        _audit.Log("PLAN_DELETE", adminId, $"plan={p.Name}");
    }
}
