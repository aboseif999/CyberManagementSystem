using CyberManagementSystem.Data;
using CyberManagementSystem.Helpers;
using CyberManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace CyberManagementSystem.Services;

/// <summary>Live device status (FR-05, FR-06), hardware inventory (FR-07) and maintenance logs (FR-08).</summary>
public class DeviceService
{
    private readonly AppDbContext _db;
    private readonly IAuditService _audit;
    private readonly IClock _clock;
    public DeviceService(AppDbContext db, IAuditService audit, IClock clock) { _db = db; _audit = audit; _clock = clock; }

    public Task<List<Device>> GetAllAsync() => _db.Devices.OrderBy(d => d.Name).AsNoTracking().ToListAsync();
    public Task<List<Device>> GetAvailableAsync() =>
        _db.Devices.Where(d => d.Status == DeviceStatus.Available).OrderBy(d => d.Name).AsNoTracking().ToListAsync();
    public Task<Device?> GetAsync(int id) => _db.Devices.AsNoTracking().FirstOrDefaultAsync(d => d.DeviceId == id);

    /// <summary>
    /// FR-06: staff change a device status. A device with a running session cannot be set to Available or
    /// Maintenance by hand (close or move the session first). Every change is audited.
    /// </summary>
    public async Task ChangeStatusAsync(int deviceId, DeviceStatus newStatus, int userId)
    {
        var d = await _db.Devices.FindAsync(deviceId) ?? throw new BusinessRuleException("Device not found.");
        if (d.Status == newStatus) return;
        var hasOpenSession = await _db.Sessions.AnyAsync(s => s.DeviceId == deviceId && s.Status != SessionStatus.Closed);
        if (hasOpenSession) throw new BusinessRuleException($"{d.Name} has a running session. Close or move it first.");
        var old = d.Status;
        d.Status = newStatus;
        await _db.SaveChangesAsync();
        _audit.Log("DEVICE_STATUS", userId, $"device={d.Name} {old}->{newStatus}");
    }

    // ----- Hardware inventory (admin) -----
    public async Task SaveAsync(Device input, int adminId)
    {
        if (string.IsNullOrWhiteSpace(input.Name)) throw new BusinessRuleException("Name is required.");
        if (await _db.Devices.AnyAsync(d => d.Name == input.Name && d.DeviceId != input.DeviceId))
            throw new BusinessRuleException("A device with this name already exists.");
        if (input.DeviceId == 0) { input.Status = DeviceStatus.Available; _db.Devices.Add(input); }
        else
        {
            var d = await _db.Devices.FindAsync(input.DeviceId) ?? throw new BusinessRuleException("Device not found.");
            d.Name = input.Name; d.Type = input.Type;   // status is changed only through ChangeStatusAsync
        }
        await _db.SaveChangesAsync();
        _audit.Log(input.DeviceId == 0 ? "DEVICE_ADD" : "DEVICE_EDIT", adminId, $"device={input.Name} type={input.Type}");
    }

    public async Task DeleteAsync(int id, int adminId)
    {
        var d = await _db.Devices.FindAsync(id) ?? throw new BusinessRuleException("Device not found.");
        if (await _db.Sessions.AnyAsync(s => s.DeviceId == id))
            throw new BusinessRuleException("This device has session history. Set it to Maintenance instead of deleting.");
        _db.Devices.Remove(d);
        await _db.SaveChangesAsync();
        _audit.Log("DEVICE_DELETE", adminId, $"device={d.Name}");
    }

    // ----- Maintenance logs (admin) -----
    public Task<List<MaintenanceLog>> GetLogsAsync(int? deviceId = null) =>
        _db.MaintenanceLogs.Include(m => m.Device).Where(m => deviceId == null || m.DeviceId == deviceId)
            .OrderByDescending(m => m.LogDate).ThenByDescending(m => m.LogId).AsNoTracking().ToListAsync();

    public async Task AddLogAsync(int deviceId, DateTime date, string notes, int adminId)
    {
        if (string.IsNullOrWhiteSpace(notes)) throw new BusinessRuleException("Notes are required.");
        var d = await _db.Devices.FindAsync(deviceId) ?? throw new BusinessRuleException("Device not found.");
        _db.MaintenanceLogs.Add(new MaintenanceLog { DeviceId = deviceId, LogDate = date.Date, Notes = notes.Trim() });
        await _db.SaveChangesAsync();
        _audit.Log("MAINTENANCE_LOG", adminId, $"device={d.Name}");
    }

    public async Task DeleteLogAsync(int logId, int adminId)
    {
        var l = await _db.MaintenanceLogs.FindAsync(logId);
        if (l == null) return;
        _db.MaintenanceLogs.Remove(l);
        await _db.SaveChangesAsync();
        _audit.Log("MAINTENANCE_DELETE", adminId, $"log={logId}");
    }
}
