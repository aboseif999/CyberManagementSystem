using System.ComponentModel.DataAnnotations;
namespace CyberManagementSystem.Models;

/// <summary>Table DEVICE: a PC or a console in the lounge (FR-05..FR-08).</summary>
public class Device
{
    [Key] public int DeviceId { get; set; }
    [Required, StringLength(50)] public string Name { get; set; } = "";
    public DeviceType Type { get; set; }
    public DeviceStatus Status { get; set; } = DeviceStatus.Available;

    public List<Session> Sessions { get; set; } = new();
    public List<MaintenanceLog> MaintenanceLogs { get; set; } = new();

    /// <summary>Class diagram method isAvailable().</summary>
    public bool IsAvailable() => Status == DeviceStatus.Available;
}
