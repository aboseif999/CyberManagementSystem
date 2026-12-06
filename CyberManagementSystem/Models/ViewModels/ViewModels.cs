using System.ComponentModel.DataAnnotations;
using CyberManagementSystem.Models;
using CyberManagementSystem.Services;

namespace CyberManagementSystem.Models.ViewModels;

public class LoginViewModel
{
    [Required, Display(Name = "User ID or e-mail")] public string Login { get; set; } = "";
    [Required, DataType(DataType.Password)] public string Password { get; set; } = "";
}

/// <summary>One tile of the live dashboard (FR-05): a device plus its running session, if any.</summary>
public class DeviceCard
{
    public Device Device { get; set; } = null!;
    public Session? Session { get; set; }
    public decimal CurrentBill { get; set; }
    public TimeSpan? Remaining { get; set; }
    public TimeSpan Elapsed { get; set; }
    public bool TimeUp { get; set; }
}

public class DashboardViewModel
{
    public List<DeviceCard> Cards { get; set; } = new();
    public List<(Session Session, decimal Total)> AwaitingPayment { get; set; } = new();
    public List<ItemRequest> ItemRequests { get; set; } = new();
    public List<SupportRequest> SupportRequests { get; set; } = new();
}

public class StartSessionViewModel
{
    public List<Device> AllDevices { get; set; } = new();
    public List<PricingPlan> Plans { get; set; } = new();
    public int DeviceId { get; set; }
    public int PlanId { get; set; }
    public string CustomerQuery { get; set; } = "";
    public int Minutes { get; set; } = 60;
}

public class PosViewModel
{
    public List<Session> Sessions { get; set; } = new();
    public Session? Selected { get; set; }
    public List<Product> Products { get; set; } = new();
    public BillBreakdown? Bill { get; set; }
}

public class PayViewModel
{
    public Session Session { get; set; } = null!;
    public PaymentQuote Quote { get; set; } = null!;
    public int PointsRequested { get; set; }
    public int MaxPoints { get; set; }
}

public class ReceiptViewModel
{
    public Session Session { get; set; } = null!;
    public BillBreakdown Bill { get; set; } = null!;
}
