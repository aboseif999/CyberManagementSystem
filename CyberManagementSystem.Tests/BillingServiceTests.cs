using CyberManagementSystem.Models;
using CyberManagementSystem.Services;
using Xunit;

namespace CyberManagementSystem.Tests;

/// <summary>Tests for FR-19 (bill accurate to the second) and FR-23 (loyalty).</summary>
public class BillingServiceTests
{
    private static readonly DateTime T0 = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);
    private readonly BillingService _billing = new();
    private static Session NewSession(decimal pricePerHour) => new()
    {
        StartTime = T0, Status = SessionStatus.Active,
        Plan = new PricingPlan { Name = "P", PricePerHour = pricePerHour }
    };

    [Fact]
    public void OneHour_AtTwentyPerHour_CostsTwenty()
    {
        var bill = _billing.Calculate(NewSession(20m), T0.AddHours(1));
        Assert.Equal(3600, bill.BilledSeconds);
        Assert.Equal(20.00m, bill.TimeCost);
    }

    [Fact]
    public void Bill_IsAccurateToTheSecond()
    {
        // 1801 s x 20 / 3600 = 10.00555 -> rounds to 10.01 ; 1800 s = exactly 10.00
        Assert.Equal(10.01m, _billing.Calculate(NewSession(20m), T0.AddSeconds(1801)).TimeCost);
        Assert.Equal(10.00m, _billing.Calculate(NewSession(20m), T0.AddSeconds(1800)).TimeCost);
    }

    [Fact]
    public void PausedTime_IsNotBilled()
    {
        var s = NewSession(20m);
        s.PausedSeconds = 1800;                                  // half an hour paused in the past
        var bill = _billing.Calculate(s, T0.AddHours(1));
        Assert.Equal(1800, bill.BilledSeconds);
        Assert.Equal(10.00m, bill.TimeCost);
    }

    [Fact]
    public void OrderedItems_AreAddedToTheBill()
    {
        var s = NewSession(20m);
        s.OrderItems.Add(new OrderItem { Quantity = 2, UnitPrice = 20m });   // 40
        s.OrderItems.Add(new OrderItem { Quantity = 1, UnitPrice = 15m });   // 15
        var bill = _billing.Calculate(s, T0.AddHours(1));
        Assert.Equal(55m, bill.ItemsTotal);
        Assert.Equal(75m, bill.Subtotal);
    }

    [Fact]
    public void PrepaidSession_NeverBillsPastItsPlannedEnd()
    {
        var s = NewSession(20m);
        s.EndTime = T0.AddMinutes(30);                           // 30 minutes booked
        var bill = _billing.Calculate(s, T0.AddHours(3));        // customer forgot to leave
        Assert.Equal(1800, bill.BilledSeconds);
        Assert.True(_billing.IsTimeUp(s, T0.AddHours(3)));       // FR-14: PC must be locked
        Assert.False(_billing.IsTimeUp(s, T0.AddMinutes(10)));
    }

    [Fact]
    public void RedeemingLoyaltyPoints_ReducesTheAmountDue()
    {
        var bill = new BillBreakdown(3600, 50m, 0m);
        var quote = _billing.Quote(bill, customerPoints: 200, pointsRequested: 100);   // 100 points = 10.00
        Assert.Equal(100, quote.PointsRedeemed);
        Assert.Equal(10.00m, quote.Discount);
        Assert.Equal(40.00m, quote.AmountDue);
        Assert.Equal(4, quote.PointsEarned);                     // 1 point per 10 EGP paid
    }

    [Fact]
    public void Redemption_IsLimitedByBalanceAndByBillAmount()
    {
        var bill = new BillingServiceTestsHelper().Bill(5m);     // bill of 5.00 = 50 points at most
        Assert.Equal(50, _billing.MaxRedeemablePoints(bill.Subtotal, 1000));
        Assert.Equal(30, _billing.MaxRedeemablePoints(bill.Subtotal, 30));
        Assert.Equal(0, _billing.Quote(bill, 0, 999).PointsRedeemed);
    }

    private class BillingServiceTestsHelper { public BillBreakdown Bill(decimal total) => new(0, total, 0m); }
}
