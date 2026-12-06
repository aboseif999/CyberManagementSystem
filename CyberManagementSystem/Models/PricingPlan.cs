using System.ComponentModel.DataAnnotations;
namespace CyberManagementSystem.Models;

/// <summary>Table PRICING_PLAN (FR-20): Regular, VIP, Gaming...</summary>
public class PricingPlan
{
    [Key] public int PlanId { get; set; }
    [Required, StringLength(50)] public string Name { get; set; } = "";
    [Range(0.01, 100000)] public decimal PricePerHour { get; set; }
    public List<Session> Sessions { get; set; } = new();

    /// <summary>Class diagram method calculateCost(): cost of a number of seconds, to the second.</summary>
    public decimal CalculateCost(long seconds) =>
        Math.Round(seconds * PricePerHour / 3600m, 2, MidpointRounding.AwayFromZero);
}
