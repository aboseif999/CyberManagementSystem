using System.ComponentModel.DataAnnotations;
namespace CyberManagementSystem.Models;

/// <summary>Table MAINTENANCE_LOG (FR-08): repair / maintenance notes per device.</summary>
public class MaintenanceLog
{
    [Key] public int LogId { get; set; }
    public int DeviceId { get; set; }
    [DataType(DataType.Date)] public DateTime LogDate { get; set; }
    [Required] public string Notes { get; set; } = "";
    public Device? Device { get; set; }
}
