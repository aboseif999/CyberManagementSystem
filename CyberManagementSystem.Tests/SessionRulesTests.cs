using CyberManagementSystem.Helpers;
using CyberManagementSystem.Models;
using Xunit;

namespace CyberManagementSystem.Tests;

/// <summary>Tests for session rules: FR-09..FR-13 (start, busy/maintenance, pause/resume, close, move).</summary>
public class SessionRulesTests : IDisposable
{
    private readonly TestEnv _t = new();
    public void Dispose() => _t.Dispose();

    [Fact]
    public async Task Start_MarksDeviceBusy_AndWritesAudit()
    {
        var s = await _t.Sessions.StartAsync(2, 3, 1, 1, 60);
        Assert.Equal(SessionStatus.Active, s.Status);
        Assert.Equal(DeviceStatus.Busy, (await _t.Db.Devices.FindAsync(1))!.Status);
        Assert.Contains("SESSION_START", _t.Audit.Actions);
    }

    [Fact]
    public async Task Cannot_OpenSession_OnBusyDevice()
    {
        await _t.Sessions.StartAsync(2, 3, 1, 1, 60);
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => _t.Sessions.StartAsync(2, 4, 1, 1, 60));
        Assert.Contains("busy", ex.Message);
    }

    [Fact]
    public async Task Cannot_OpenSession_OnMaintenanceDevice()
    {
        (await _t.Db.Devices.FindAsync(2))!.Status = DeviceStatus.Maintenance;
        await _t.Db.SaveChangesAsync();
        var ex = await Assert.ThrowsAsync<BusinessRuleException>(() => _t.Sessions.StartAsync(2, 3, 2, 1, 60));
        Assert.Contains("maintenance", ex.Message);
    }

    [Fact]
    public async Task Customer_CannotHaveTwoOpenSessions()
    {
        await _t.Sessions.StartAsync(2, 3, 1, 1, 60);
        await Assert.ThrowsAsync<BusinessRuleException>(() => _t.Sessions.StartAsync(2, 3, 2, 1, 60));
    }

    [Fact]
    public async Task PauseAndResume_FreezeTheClock_AndPushTheEndBack()
    {
        var s = await _t.Sessions.StartAsync(2, 3, 1, 1, 60);              // planned end = 11:00
        _t.Clock.Advance(TimeSpan.FromMinutes(10));
        await _t.Sessions.PauseAsync(s.SessionId, 2);
        Assert.Equal(SessionStatus.Paused, (await _t.Db.Sessions.FindAsync(s.SessionId))!.Status);

        _t.Clock.Advance(TimeSpan.FromMinutes(20));                         // 20 minutes paused
        await _t.Sessions.ResumeAsync(s.SessionId, 2);

        var saved = (await _t.Db.Sessions.FindAsync(s.SessionId))!;
        Assert.Equal(SessionStatus.Active, saved.Status);
        Assert.Equal(1200, saved.PausedSeconds);
        Assert.Equal(new DateTime(2026, 12, 1, 11, 20, 0, DateTimeKind.Utc), saved.EndTime);   // 11:00 + 20 min
    }

    [Fact]
    public async Task Cannot_PauseTwice_Or_ResumeAnActiveSession()
    {
        var s = await _t.Sessions.StartAsync(2, 3, 1, 1, 60);
        await Assert.ThrowsAsync<BusinessRuleException>(() => _t.Sessions.ResumeAsync(s.SessionId, 2));
        await _t.Sessions.PauseAsync(s.SessionId, 2);
        await Assert.ThrowsAsync<BusinessRuleException>(() => _t.Sessions.PauseAsync(s.SessionId, 2));
    }

    [Fact]
    public async Task Close_StopsTimer_FreesDevice_AndBillExcludesPause()
    {
        var s = await _t.Sessions.StartAsync(2, 3, 1, 1, 0);                // open-ended
        _t.Clock.Advance(TimeSpan.FromMinutes(30));
        await _t.Sessions.PauseAsync(s.SessionId, 2);
        _t.Clock.Advance(TimeSpan.FromMinutes(15));
        var closed = await _t.Sessions.CloseAsync(s.SessionId, 2);           // closed while paused

        Assert.Equal(SessionStatus.Closed, closed.Status);
        Assert.Equal(DeviceStatus.Available, (await _t.Db.Devices.FindAsync(1))!.Status);
        var full = await _t.Sessions.GetWithDetailsAsync(s.SessionId);
        var bill = _t.Billing.Calculate(full!, _t.Clock.UtcNow.AddHours(5));  // later "now" must not change a closed bill
        Assert.Equal(1800, bill.BilledSeconds);                              // 30 min of play, 15 min pause not billed
        Assert.Equal(10.00m, bill.TimeCost);
        await Assert.ThrowsAsync<BusinessRuleException>(() => _t.Sessions.CloseAsync(s.SessionId, 2));
    }

    [Fact]
    public async Task Move_SwapsDeviceStatuses()
    {
        var s = await _t.Sessions.StartAsync(2, 3, 1, 1, 60);
        await _t.Sessions.MoveAsync(s.SessionId, 2, 2);
        Assert.Equal(DeviceStatus.Available, (await _t.Db.Devices.FindAsync(1))!.Status);
        Assert.Equal(DeviceStatus.Busy, (await _t.Db.Devices.FindAsync(2))!.Status);
        Assert.Equal(2, (await _t.Db.Sessions.FindAsync(s.SessionId))!.DeviceId);
    }

    [Fact]
    public async Task Cannot_Move_ToABusyDevice()
    {
        var s1 = await _t.Sessions.StartAsync(2, 3, 1, 1, 60);
        await _t.Sessions.StartAsync(2, 4, 2, 1, 60);
        await Assert.ThrowsAsync<BusinessRuleException>(() => _t.Sessions.MoveAsync(s1.SessionId, 2, 2));
    }
}
