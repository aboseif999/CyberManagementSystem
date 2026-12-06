using CyberManagementSystem.Data;
using CyberManagementSystem.Helpers;
using CyberManagementSystem.Models;
using CyberManagementSystem.Services;
using Xunit;

namespace CyberManagementSystem.Tests;

/// <summary>Payments + loyalty (FR-22, FR-23), POS (FR-21), permissions (FR-02) and passwords (NFR security).</summary>
public class PaymentPosAndSecurityTests : IDisposable
{
    private readonly TestEnv _t = new();
    public void Dispose() => _t.Dispose();

    /// <summary>Customer 3 (100 points) plays 1 hour at 20 EGP and buys 2 Cola (40): bill = 60.</summary>
    private async Task<int> ClosedSessionWithBill60Async()
    {
        var s = await _t.Sessions.StartAsync(2, 3, 1, 1, 0);
        await _t.Pos.AddItemAsync(s.SessionId, 1, 2, 2);
        _t.Clock.Advance(TimeSpan.FromHours(1));
        await _t.Sessions.CloseAsync(s.SessionId, 2);
        return s.SessionId;
    }

    [Fact]
    public async Task Payment_RedeemsPoints_AwardsNewPoints_AndIsAudited()
    {
        var id = await ClosedSessionWithBill60Async();
        var p = await _t.Payments.PayAsync(id, PaymentMethod.Cash, pointsToRedeem: 100, staffId: 2);

        Assert.Equal(10.00m, p.Discount);                    // 100 points x 0.10
        Assert.Equal(50.00m, p.Total);                       // 60 - 10
        // 100 - 100 redeemed + 5 earned (50 / 10)
        Assert.Equal(5, (await _t.Db.Users.FindAsync(3))!.LoyaltyPoints);
        Assert.Contains("PAYMENT", _t.Audit.Actions);
    }

    [Fact]
    public async Task Session_CanBePaidOnlyOnce()
    {
        var id = await ClosedSessionWithBill60Async();
        await _t.Payments.PayAsync(id, PaymentMethod.Card, 0, 2);
        await Assert.ThrowsAsync<BusinessRuleException>(() => _t.Payments.PayAsync(id, PaymentMethod.Card, 0, 2));
    }

    [Fact]
    public async Task Cannot_RedeemMorePointsThanTheMemberHas()
    {
        var id = await ClosedSessionWithBill60Async();
        await Assert.ThrowsAsync<BusinessRuleException>(() => _t.Payments.PayAsync(id, PaymentMethod.Cash, 101, 2));
    }

    [Fact]
    public async Task Cannot_Pay_BeforeTheSessionIsClosed()
    {
        var s = await _t.Sessions.StartAsync(2, 3, 1, 1, 60);
        await Assert.ThrowsAsync<BusinessRuleException>(() => _t.Payments.PayAsync(s.SessionId, PaymentMethod.Cash, 0, 2));
    }

    [Fact]
    public async Task Pos_ReducesStock_AndRejectsMoreThanInStock()
    {
        var s = await _t.Sessions.StartAsync(2, 3, 1, 1, 60);
        await _t.Pos.AddItemAsync(s.SessionId, 1, 3, 2);                    // Cola stock 5 -> 2
        Assert.Equal(2, (await _t.Db.Products.FindAsync(1))!.Stock);
        await Assert.ThrowsAsync<BusinessRuleException>(() => _t.Pos.AddItemAsync(s.SessionId, 1, 3, 2));
    }

    [Theory]
    [InlineData(UserRole.Admin, Area.Admin, true)]
    [InlineData(UserRole.Admin, Area.Staff, true)]      // the admin can also do everything the staff can
    [InlineData(UserRole.Admin, Area.Customer, false)]
    [InlineData(UserRole.Staff, Area.Admin, false)]
    [InlineData(UserRole.Staff, Area.Staff, true)]
    [InlineData(UserRole.Staff, Area.Customer, false)]
    [InlineData(UserRole.Customer, Area.Admin, false)]
    [InlineData(UserRole.Customer, Area.Staff, false)]
    [InlineData(UserRole.Customer, Area.Customer, true)]
    public void Permissions_FollowTheRoleMatrix(UserRole role, Area area, bool expected)
        => Assert.Equal(expected, AccessControl.IsAllowed(role, area));

    [Fact]
    public void Passwords_AreHashed_WithSalt_AndVerified()
    {
        var h1 = PasswordHasher.Hash("Secret@1");
        var h2 = PasswordHasher.Hash("Secret@1");
        Assert.DoesNotContain("Secret@1", h1);
        Assert.NotEqual(h1, h2);                               // random salt
        Assert.True(PasswordHasher.Verify("Secret@1", h1));
        Assert.False(PasswordHasher.Verify("wrong", h1));
    }

    [Fact]
    public async Task Login_WorksWithIdOrEmail_AndRejectsWrongPassword()
    {
        var auth = new AuthService(_t.Db, _t.Audit);
        Assert.NotNull(await auth.AuthenticateAsync("2", "pw1234"));          // by user_id
        Assert.NotNull(await auth.AuthenticateAsync("s@t.com", "pw1234"));    // by e-mail
        Assert.Null(await auth.AuthenticateAsync("2", "bad"));
        Assert.Null(await auth.AuthenticateAsync("999", "pw1234"));
    }

    [Fact]
    public async Task Members_CannotShareAnEmail()
    {
        var users = new UserService(_t.Db, _t.Audit);
        await Assert.ThrowsAsync<BusinessRuleException>(() => users.RegisterMemberAsync("Dup", "c1@t.com", "pw1234", 2));
        var m = await users.RegisterMemberAsync("New Member", "new@t.com", "pw1234", 2);
        Assert.Equal(UserRole.Customer, m.Role);
        Assert.Equal(0, m.LoyaltyPoints);
    }

    [Fact]
    public async Task DeviceStatusChange_IsAudited_AndBlockedWhileSessionRuns()
    {
        var devices = new DeviceService(_t.Db, _t.Audit, _t.Clock);
        await devices.ChangeStatusAsync(3, DeviceStatus.Maintenance, 2);
        Assert.Contains("DEVICE_STATUS", _t.Audit.Actions);

        await _t.Sessions.StartAsync(2, 3, 1, 1, 60);
        await Assert.ThrowsAsync<BusinessRuleException>(() => devices.ChangeStatusAsync(1, DeviceStatus.Available, 2));
    }
}
