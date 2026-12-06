using System.ComponentModel.DataAnnotations;
namespace CyberManagementSystem.Models;

/// <summary>
/// Table PAYMENT (FR-22). One payment per session (UNIQUE session_id).
/// Total = amount actually paid after the loyalty discount. Discount = value of redeemed points.
/// </summary>
public class Payment
{
    [Key] public int PaymentId { get; set; }
    public int SessionId { get; set; }
    public decimal Total { get; set; }
    public decimal Discount { get; set; }
    public PaymentMethod Method { get; set; }
    public DateTime PaidAt { get; set; }
    public Session? Session { get; set; }
}
