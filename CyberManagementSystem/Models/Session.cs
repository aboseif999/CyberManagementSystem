using System.ComponentModel.DataAnnotations;
namespace CyberManagementSystem.Models;

/// <summary>
/// Table SESSION. Links a customer, the staff member who opened it, a device and a plan.
/// Business rules live in SessionService / BillingService, not here.
///
/// How the ERD columns are used (our assumption, see README):
///  * EndTime while Active/Paused = the PLANNED end (start + booked minutes), or null for an open-ended session.
///  * EndTime when Closed         = the real end of the session.
///  * PausedSeconds               = total seconds spent paused (already finished pauses).
///  * PausedAt (extra column)     = when the current pause began; null if not paused.
/// </summary>
public class Session
{
    [Key] public int SessionId { get; set; }
    public int CustomerId { get; set; }
    public int StaffId { get; set; }
    public int DeviceId { get; set; }
    public int PlanId { get; set; }

    public DateTime StartTime { get; set; }
    public DateTime? EndTime { get; set; }
    public int PausedSeconds { get; set; }
    public SessionStatus Status { get; set; } = SessionStatus.Active;

    /// <summary>EXTRA column not in the ERD. Needed so a pause survives a server restart. See README.</summary>
    public DateTime? PausedAt { get; set; }

    public User? Customer { get; set; }
    public User? Staff { get; set; }
    public Device? Device { get; set; }
    public PricingPlan? Plan { get; set; }
    public List<OrderItem> OrderItems { get; set; } = new();
    public Payment? Payment { get; set; }                       // 0..1 (a session is settled by at most one payment)
}
