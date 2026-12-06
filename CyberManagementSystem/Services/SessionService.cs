using CyberManagementSystem.Data;
using CyberManagementSystem.Helpers;
using CyberManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace CyberManagementSystem.Services;

/// <summary>
/// Session rules (FR-09..FR-14): start, pause, resume, close, move.
/// Every public method is one short database transaction (SaveChanges) so it stays far below 1 second.
/// </summary>
public class SessionService
{
    private readonly AppDbContext _db;
    private readonly IClock _clock;
    private readonly IAuditService _audit;

    public SessionService(AppDbContext db, IClock clock, IAuditService audit)
    {
        _db = db; _clock = clock; _audit = audit;
    }

    /// <summary>
    /// UC-01 Start Session. Rules: device must exist and be Available (FR-10), customer must exist and not
    /// already have an open session, plan must exist. minutes = 0 means "open ended" (pay for what you use).
    /// </summary>
    public async Task<Session> StartAsync(int staffId, int customerId, int deviceId, int planId, int minutes)
    {
        if (minutes < 0 || minutes > 24 * 60) throw new BusinessRuleException("Minutes must be between 0 and 1440.");

        var device = await _db.Devices.FindAsync(deviceId) ?? throw new BusinessRuleException("Device not found.");
        // FR-10: refuse busy or maintenance devices.
        if (device.Status == DeviceStatus.Busy) throw new BusinessRuleException($"{device.Name} is busy. Please select another device.");
        if (device.Status == DeviceStatus.Maintenance) throw new BusinessRuleException($"{device.Name} is under maintenance. Please select another device.");

        var customer = await _db.Users.FindAsync(customerId);
        if (customer is null || customer.Role != UserRole.Customer) throw new BusinessRuleException("Customer not found. Register the member first.");
        var plan = await _db.PricingPlans.FindAsync(planId) ?? throw new BusinessRuleException("Pricing plan not found.");

        if (await _db.Sessions.AnyAsync(s => s.CustomerId == customerId && s.Status != SessionStatus.Closed))
            throw new BusinessRuleException($"{customer.Name} already has an open session.");

        var now = _clock.UtcNow;
        var session = new Session
        {
            CustomerId = customerId, StaffId = staffId, DeviceId = deviceId, PlanId = planId,
            StartTime = now,
            EndTime = minutes > 0 ? now.AddMinutes(minutes) : null,   // planned end (null = open ended)
            Status = SessionStatus.Active
        };
        device.Status = DeviceStatus.Busy;                             // postcondition of UC-01
        _db.Sessions.Add(session);
        await _db.SaveChangesAsync();

        _audit.Log("SESSION_START", staffId, $"session={session.SessionId} customer={customerId} device={device.Name} plan={plan.Name} minutes={minutes}");
        return session;
    }

    /// <summary>FR-11: pause. The clock (and the customer's countdown) is frozen.</summary>
    public async Task PauseAsync(int sessionId, int staffId)
    {
        var s = await GetOpenAsync(sessionId);
        if (s.Status != SessionStatus.Active) throw new BusinessRuleException("Only an active session can be paused.");
        s.Status = SessionStatus.Paused;
        s.PausedAt = _clock.UtcNow;
        await _db.SaveChangesAsync();
        _audit.Log("SESSION_PAUSE", staffId, $"session={sessionId}");
    }

    /// <summary>FR-11: resume. Paused time is added to PausedSeconds and the planned end is pushed back by the same amount.</summary>
    public async Task ResumeAsync(int sessionId, int staffId)
    {
        var s = await GetOpenAsync(sessionId);
        if (s.Status != SessionStatus.Paused) throw new BusinessRuleException("Only a paused session can be resumed.");
        var pausedFor = FinishPause(s, _clock.UtcNow);
        s.Status = SessionStatus.Active;
        if (s.EndTime.HasValue) s.EndTime = s.EndTime.Value.AddSeconds(pausedFor);
        await _db.SaveChangesAsync();
        _audit.Log("SESSION_RESUME", staffId, $"session={sessionId} pausedSeconds={pausedFor}");
    }

    /// <summary>
    /// FR-12: close. Stops the timer, frees the device. The bill is generated from the closed session
    /// by BillingService and paid on the payment screen.
    /// </summary>
    public async Task<Session> CloseAsync(int sessionId, int staffId)
    {
        var s = await GetOpenAsync(sessionId);
        var now = _clock.UtcNow;
        if (s.Status == SessionStatus.Paused) FinishPause(s, now);     // closing while paused: count the pause

        // A prepaid session never bills past its planned end.
        var end = s.EndTime.HasValue && s.EndTime.Value < now ? s.EndTime.Value : now;
        s.EndTime = end;
        s.Status = SessionStatus.Closed;
        s.Device!.Status = DeviceStatus.Available;
        await _db.SaveChangesAsync();
        _audit.Log("SESSION_CLOSE", staffId, $"session={sessionId} device={s.Device.Name}");
        return s;
    }

    /// <summary>FR-13: move a running session to another PC. The target must be Available.</summary>
    public async Task MoveAsync(int sessionId, int newDeviceId, int staffId)
    {
        var s = await GetOpenAsync(sessionId);
        if (s.DeviceId == newDeviceId) throw new BusinessRuleException("The session is already on this device.");
        var target = await _db.Devices.FindAsync(newDeviceId) ?? throw new BusinessRuleException("Target device not found.");
        if (target.Status != DeviceStatus.Available)
            throw new BusinessRuleException($"{target.Name} is not available ({target.Status}).");

        var oldName = s.Device!.Name;
        s.Device.Status = DeviceStatus.Available;
        target.Status = DeviceStatus.Busy;
        s.DeviceId = newDeviceId;
        s.Device = target;
        await _db.SaveChangesAsync();
        _audit.Log("SESSION_MOVE", staffId, $"session={sessionId} from={oldName} to={target.Name}");
    }

    // ---------- queries ----------

    /// <summary>All sessions that are not closed (Active or Paused), with what the dashboard needs.</summary>
    public Task<List<Session>> GetOpenSessionsAsync() =>
        _db.Sessions.Include(s => s.Customer).Include(s => s.Device).Include(s => s.Plan).Include(s => s.OrderItems)
            .Where(s => s.Status != SessionStatus.Closed).AsNoTracking().ToListAsync();

    /// <summary>Closed sessions that still have no payment ("awaiting payment").</summary>
    public Task<List<Session>> GetUnpaidClosedAsync() =>
        _db.Sessions.Include(s => s.Customer).Include(s => s.Device).Include(s => s.Plan).Include(s => s.OrderItems)
            .Where(s => s.Status == SessionStatus.Closed && s.Payment == null).AsNoTracking().ToListAsync();

    /// <summary>The customer's current open session (used by the customer portal).</summary>
    public Task<Session?> GetOpenForCustomerAsync(int customerId) =>
        _db.Sessions.Include(s => s.Device).Include(s => s.Plan).Include(s => s.OrderItems).ThenInclude(i => i.Product)
            .Where(s => s.CustomerId == customerId && s.Status != SessionStatus.Closed)
            .AsNoTracking().FirstOrDefaultAsync();

    public Task<Session?> GetWithDetailsAsync(int sessionId) =>
        _db.Sessions.Include(s => s.Customer).Include(s => s.Staff).Include(s => s.Device).Include(s => s.Plan)
            .Include(s => s.OrderItems).ThenInclude(i => i.Product).Include(s => s.Payment)
            .FirstOrDefaultAsync(s => s.SessionId == sessionId);

    // ---------- helpers ----------

    private async Task<Session> GetOpenAsync(int sessionId)
    {
        var s = await _db.Sessions.Include(x => x.Device).FirstOrDefaultAsync(x => x.SessionId == sessionId)
                ?? throw new BusinessRuleException("Session not found.");
        if (s.Status == SessionStatus.Closed) throw new BusinessRuleException("The session is already closed.");
        return s;
    }

    /// <summary>Adds the running pause to PausedSeconds and clears PausedAt. Returns the seconds of this pause.</summary>
    private static int FinishPause(Session s, DateTime now)
    {
        var seconds = s.PausedAt.HasValue ? (int)Math.Max(0, Math.Floor((now - s.PausedAt.Value).TotalSeconds)) : 0;
        s.PausedSeconds += seconds;
        s.PausedAt = null;
        return seconds;
    }
}
