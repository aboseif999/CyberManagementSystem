using CyberManagementSystem.Models;

namespace CyberManagementSystem.Services;

/// <summary>Result of a bill calculation. All amounts are in the lounge currency (EGP).</summary>
public record BillBreakdown(long BilledSeconds, decimal TimeCost, decimal ItemsTotal)
{
    public decimal Subtotal => TimeCost + ItemsTotal;
}

/// <summary>What the customer will pay after redeeming loyalty points.</summary>
public record PaymentQuote(BillBreakdown Bill, int PointsRedeemed, decimal Discount, decimal AmountDue, int PointsEarned);

/// <summary>
/// ALL billing maths lives here and only here (FR-19, FR-23, requirement 6).
///
///   billed seconds = (end or now) - start - paused time          (never negative)
///   time cost      = billed seconds x price per hour / 3600       (to the second)
///   bill           = time cost + sum(quantity x unit price) of ordered items
///   amount due     = bill - loyalty discount
///
/// The class has no database access, so it is easy to unit-test.
/// </summary>
public class BillingService
{
    /// <summary>1 loyalty point is worth 0.10 EGP when redeemed (assumption, see README).</summary>
    public const decimal PointValue = 0.10m;
    /// <summary>The customer earns 1 point for every 10 EGP actually paid (assumption, see README).</summary>
    public const decimal EgpPerEarnedPoint = 10m;

    /// <summary>Seconds that count for billing. Paused time is not billed.</summary>
    public long GetBilledSeconds(Session s, DateTime now)
    {
        DateTime reference = s.Status switch
        {
            SessionStatus.Closed => s.EndTime ?? now,          // real end time
            SessionStatus.Paused => s.PausedAt ?? now,         // the clock is frozen while paused
            _ => now
        };

        // Prepaid session: the clock never runs past the planned end.
        if (s.Status != SessionStatus.Closed && s.EndTime.HasValue && reference > s.EndTime.Value)
            reference = s.EndTime.Value;

        var seconds = (long)Math.Floor((reference - s.StartTime).TotalSeconds) - s.PausedSeconds;
        return Math.Max(0, seconds);
    }

    /// <summary>Remaining prepaid time, or null for an open-ended session (FR-15, FR-17).</summary>
    public TimeSpan? GetRemaining(Session s, DateTime now)
    {
        if (s.Status == SessionStatus.Closed) return TimeSpan.Zero;
        if (!s.EndTime.HasValue) return null;
        var from = s.Status == SessionStatus.Paused ? (s.PausedAt ?? now) : now;
        var left = s.EndTime.Value - from;
        return left < TimeSpan.Zero ? TimeSpan.Zero : left;
    }

    /// <summary>True when the prepaid time is over and the PC must be locked (FR-14).</summary>
    public bool IsTimeUp(Session s, DateTime now) =>
        s.Status == SessionStatus.Closed || (GetRemaining(s, now) is { } r && r <= TimeSpan.Zero);

    /// <summary>Session must have Plan and OrderItems loaded.</summary>
    public BillBreakdown Calculate(Session s, DateTime now)
    {
        if (s.Plan is null) throw new InvalidOperationException("Session.Plan must be loaded.");
        var seconds = GetBilledSeconds(s, now);
        var timeCost = s.Plan.CalculateCost(seconds);
        var items = s.OrderItems.Sum(i => i.GetSubtotal());
        return new BillBreakdown(seconds, timeCost, items);
    }

    /// <summary>The most points that can be redeemed: limited by the balance and by the bill itself.</summary>
    public int MaxRedeemablePoints(decimal subtotal, int customerPoints)
    {
        var maxByBill = (int)Math.Floor(subtotal / PointValue);
        return Math.Max(0, Math.Min(customerPoints, maxByBill));
    }

    public int PointsEarned(decimal amountPaid) => (int)Math.Floor(amountPaid / EgpPerEarnedPoint);

    /// <summary>Builds the payment quote. Asking for more points than allowed simply caps the request.</summary>
    public PaymentQuote Quote(BillBreakdown bill, int customerPoints, int pointsRequested)
    {
        var points = Math.Clamp(pointsRequested, 0, MaxRedeemablePoints(bill.Subtotal, customerPoints));
        var discount = points * PointValue;
        var due = bill.Subtotal - discount;
        return new PaymentQuote(bill, points, discount, due, PointsEarned(due));
    }
}
