using CyberManagementSystem.Data;
using CyberManagementSystem.Models;
using Microsoft.EntityFrameworkCore;

namespace CyberManagementSystem.Services;

/// <summary>
/// A report in a neutral shape (title + summary lines + table). The same object is shown on the web page
/// and exported to Excel / PDF (FR-27), so the three outputs can never disagree.
/// </summary>
public class ReportTable
{
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public List<(string Label, string Value)> Summary { get; set; } = new();
    public string[] Columns { get; set; } = Array.Empty<string>();
    public List<string[]> Rows { get; set; } = new();
}

/// <summary>Daily report (FR-24), financial report (FR-25), hardware report (FR-26).</summary>
public class ReportService
{
    private readonly AppDbContext _db;
    private readonly BillingService _billing;
    public ReportService(AppDbContext db, BillingService billing) { _db = db; _billing = billing; }

    private static string Money(decimal v) => v.ToString("0.00");
    private static string Duration(long seconds) => TimeSpan.FromSeconds(seconds).ToString(@"hh\:mm\:ss");

    /// <summary>Local calendar day -> UTC range, because the database stores UTC.</summary>
    private static (DateTime From, DateTime To) DayRange(DateTime fromLocal, DateTime toLocalInclusive)
    {
        var from = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(fromLocal.Date, DateTimeKind.Unspecified), TimeZoneInfo.Local);
        var to = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(toLocalInclusive.Date.AddDays(1), DateTimeKind.Unspecified), TimeZoneInfo.Local);
        return (from, to);
    }

    /// <summary>FR-24: number of sessions and revenue for one day, with the time / POS breakdown (US-03).</summary>
    public async Task<ReportTable> DailyAsync(DateTime day)
    {
        var (from, to) = DayRange(day, day);
        var startedCount = await _db.Sessions.CountAsync(s => s.StartTime >= from && s.StartTime < to);
        var paid = await _db.Payments
            .Include(p => p.Session).ThenInclude(s => s!.Customer)
            .Include(p => p.Session).ThenInclude(s => s!.Device)
            .Include(p => p.Session).ThenInclude(s => s!.Plan)
            .Include(p => p.Session).ThenInclude(s => s!.OrderItems)
            .Where(p => p.PaidAt >= from && p.PaidAt < to).OrderBy(p => p.PaidAt).AsNoTracking().ToListAsync();

        var t = new ReportTable
        {
            Title = "Daily Report", Subtitle = day.ToString("dddd, dd MMM yyyy"),
            Columns = new[] { "Session", "Customer", "Device", "Plan", "Duration", "Time cost", "POS items", "Discount", "Paid", "Method" }
        };
        decimal revenue = 0, pos = 0, discounts = 0;
        foreach (var p in paid)
        {
            var s = p.Session!;
            var items = s.OrderItems.Sum(i => i.GetSubtotal());
            var timeCost = p.Total + p.Discount - items;          // what remains of the bill after POS items
            revenue += p.Total; pos += items; discounts += p.Discount;
            t.Rows.Add(new[] { s.SessionId.ToString(), s.Customer!.Name, s.Device!.Name, s.Plan!.Name,
                Duration(_billing.GetBilledSeconds(s, p.PaidAt)), Money(timeCost), Money(items), Money(p.Discount), Money(p.Total), p.Method.ToString() });
        }
        t.Summary.Add(("Sessions started", startedCount.ToString()));
        t.Summary.Add(("Sessions paid", paid.Count.ToString()));
        t.Summary.Add(("Total revenue (EGP)", Money(revenue)));
        t.Summary.Add(("  of which session time", Money(revenue + discounts - pos)));
        t.Summary.Add(("  of which POS sales", Money(pos)));
        t.Summary.Add(("Loyalty discounts given", Money(discounts)));
        return t;
    }

    /// <summary>FR-25: revenue history between two dates, one row per day.</summary>
    public async Task<ReportTable> FinancialAsync(DateTime fromDay, DateTime toDay)
    {
        if (toDay < fromDay) (fromDay, toDay) = (toDay, fromDay);
        var (from, to) = DayRange(fromDay, toDay);
        var payments = await _db.Payments.Where(p => p.PaidAt >= from && p.PaidAt < to).AsNoTracking().ToListAsync();

        var t = new ReportTable
        {
            Title = "Financial Report", Subtitle = $"{fromDay:dd MMM yyyy} to {toDay:dd MMM yyyy}",
            Columns = new[] { "Date", "Payments", "Cash", "Card", "Discounts", "Revenue" }
        };
        var byDay = payments.GroupBy(p => TimeZoneInfo.ConvertTimeFromUtc(p.PaidAt, TimeZoneInfo.Local).Date).OrderBy(g => g.Key);
        foreach (var g in byDay)
            t.Rows.Add(new[] { g.Key.ToString("yyyy-MM-dd"), g.Count().ToString(),
                Money(g.Where(p => p.Method == PaymentMethod.Cash).Sum(p => p.Total)),
                Money(g.Where(p => p.Method == PaymentMethod.Card).Sum(p => p.Total)),
                Money(g.Sum(p => p.Discount)), Money(g.Sum(p => p.Total)) });

        t.Summary.Add(("Total revenue (EGP)", Money(payments.Sum(p => p.Total))));
        t.Summary.Add(("Number of payments", payments.Count.ToString()));
        t.Summary.Add(("Cash", Money(payments.Where(p => p.Method == PaymentMethod.Cash).Sum(p => p.Total))));
        t.Summary.Add(("Card", Money(payments.Where(p => p.Method == PaymentMethod.Card).Sum(p => p.Total))));
        t.Summary.Add(("Average per payment", payments.Count == 0 ? "0.00" : Money(payments.Average(p => p.Total))));
        return t;
    }

    /// <summary>FR-26: usage and maintenance history for every device.</summary>
    public async Task<ReportTable> HardwareAsync()
    {
        var devices = await _db.Devices.Include(d => d.Sessions).Include(d => d.MaintenanceLogs)
            .OrderBy(d => d.Name).AsNoTracking().ToListAsync();
        var t = new ReportTable
        {
            Title = "Hardware Report", Subtitle = "Generated " + DateTime.Now.ToString("dd MMM yyyy HH:mm"),
            Columns = new[] { "Device", "Type", "Status", "Sessions", "Hours used", "Maintenance entries", "Last maintenance", "Last note" }
        };
        foreach (var d in devices)
        {
            var closed = d.Sessions.Where(s => s.Status == SessionStatus.Closed).ToList();
            var seconds = closed.Sum(s => _billing.GetBilledSeconds(s, s.EndTime ?? DateTime.UtcNow));
            var last = d.MaintenanceLogs.OrderByDescending(m => m.LogDate).ThenByDescending(m => m.LogId).FirstOrDefault();
            t.Rows.Add(new[] { d.Name, d.Type.ToString(), d.Status.ToString(), d.Sessions.Count.ToString(),
                (seconds / 3600.0).ToString("0.00"), d.MaintenanceLogs.Count.ToString(),
                last?.LogDate.ToString("yyyy-MM-dd") ?? "-", last?.Notes ?? "-" });
        }
        t.Summary.Add(("Devices", devices.Count.ToString()));
        t.Summary.Add(("Available", devices.Count(d => d.Status == DeviceStatus.Available).ToString()));
        t.Summary.Add(("Busy", devices.Count(d => d.Status == DeviceStatus.Busy).ToString()));
        t.Summary.Add(("In maintenance", devices.Count(d => d.Status == DeviceStatus.Maintenance).ToString()));
        return t;
    }
}
