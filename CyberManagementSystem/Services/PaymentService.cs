using CyberManagementSystem.Data;
using CyberManagementSystem.Helpers;
using CyberManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace CyberManagementSystem.Services;

/// <summary>Payments with loyalty redemption (FR-22, FR-23). Maths is delegated to BillingService.</summary>
public class PaymentService
{
    private readonly AppDbContext _db;
    private readonly BillingService _billing;
    private readonly IClock _clock;
    private readonly IAuditService _audit;

    public PaymentService(AppDbContext db, BillingService billing, IClock clock, IAuditService audit)
    {
        _db = db; _billing = billing; _clock = clock; _audit = audit;
    }

    /// <summary>Preview of the payment screen: bill + what happens if the customer redeems N points.</summary>
    public async Task<(Session Session, PaymentQuote Quote)> PreviewAsync(int sessionId, int pointsRequested)
    {
        var s = await LoadAsync(sessionId);
        var quote = _billing.Quote(_billing.Calculate(s, _clock.UtcNow), s.Customer!.LoyaltyPoints, pointsRequested);
        return (s, quote);
    }

    /// <summary>
    /// Records the payment: deducts redeemed points, awards earned points, stores PAYMENT (one per session).
    /// The session must be closed first, so the bill is final.
    /// </summary>
    public async Task<Payment> PayAsync(int sessionId, PaymentMethod method, int pointsToRedeem, int staffId)
    {
        var s = await LoadAsync(sessionId);
        if (s.Status != SessionStatus.Closed) throw new BusinessRuleException("Close the session before taking payment.");
        if (s.Payment != null) throw new BusinessRuleException("This session is already paid.");
        if (pointsToRedeem < 0) throw new BusinessRuleException("Points cannot be negative.");

        var bill = _billing.Calculate(s, _clock.UtcNow);
        var customer = s.Customer!;
        if (pointsToRedeem > customer.LoyaltyPoints) throw new BusinessRuleException("The member does not have that many points.");
        if (pointsToRedeem > _billing.MaxRedeemablePoints(bill.Subtotal, customer.LoyaltyPoints))
            throw new BusinessRuleException("Points are worth more than the bill.");

        var quote = _billing.Quote(bill, customer.LoyaltyPoints, pointsToRedeem);
        var payment = new Payment
        {
            SessionId = sessionId, Total = quote.AmountDue, Discount = quote.Discount,
            Method = method, PaidAt = _clock.UtcNow
        };
        customer.LoyaltyPoints = customer.LoyaltyPoints - quote.PointsRedeemed + quote.PointsEarned;
        _db.Payments.Add(payment);
        await _db.SaveChangesAsync();   // payment + loyalty update are saved together (one transaction)

        _audit.Log("PAYMENT", staffId, $"session={sessionId} total={quote.AmountDue:0.00} discount={quote.Discount:0.00} method={method} pointsUsed={quote.PointsRedeemed} pointsEarned={quote.PointsEarned}");
        return payment;
    }

    private async Task<Session> LoadAsync(int sessionId) =>
        await _db.Sessions.Include(x => x.Customer).Include(x => x.Plan).Include(x => x.Device)
            .Include(x => x.OrderItems).ThenInclude(i => i.Product).Include(x => x.Payment)
            .FirstOrDefaultAsync(x => x.SessionId == sessionId)
        ?? throw new BusinessRuleException("Session not found.");
}
