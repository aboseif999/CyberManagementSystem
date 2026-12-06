using System.ComponentModel.DataAnnotations;
namespace CyberManagementSystem.Models;

/// <summary>Table PRODUCT: snacks and drinks sold at the POS (FR-21).</summary>
public class Product
{
    [Key] public int ProductId { get; set; }
    [Required, StringLength(50)] public string Name { get; set; } = "";
    [Range(0.01, 100000)] public decimal Price { get; set; }
    [Range(0, 100000)] public int Stock { get; set; }

    /// <summary>Class diagram method updateStock(): add (positive) or remove (negative) units.</summary>
    public void UpdateStock(int delta)
    {
        if (Stock + delta < 0) throw new InvalidOperationException($"Not enough stock for {Name}.");
        Stock += delta;
    }
}
