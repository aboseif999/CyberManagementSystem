using System.ComponentModel.DataAnnotations;
namespace CyberManagementSystem.Models;

/// <summary>Table ORDER_ITEM: one product line on a session's bill (FR-16, FR-21).</summary>
public class OrderItem
{
    [Key] public int ItemId { get; set; }
    public int SessionId { get; set; }
    public int ProductId { get; set; }
    public int Quantity { get; set; }
    /// <summary>Price at the time of sale, so later price changes do not alter old bills.</summary>
    public decimal UnitPrice { get; set; }

    public Session? Session { get; set; }
    public Product? Product { get; set; }

    /// <summary>Class diagram method getSubtotal().</summary>
    public decimal GetSubtotal() => Quantity * UnitPrice;
}
