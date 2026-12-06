using CyberManagementSystem.Helpers;
using CyberManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberManagementSystem.Controllers;

/// <summary>Reports (FR-24..FR-27): daily, financial, hardware, each exportable to Excel or PDF. Admin only.</summary>
[Authorize(Policy = AccessControl.AdminPolicy)]
public class ReportsController : BaseController
{
    private readonly ReportService _reports;
    private readonly ExportService _export;
    public ReportsController(ReportService reports, ExportService export) { _reports = reports; _export = export; }

    public IActionResult Index() => View();

    [HttpGet]
    public async Task<IActionResult> Daily(DateTime? date)
    {
        var d = date ?? DateTime.Today;
        ViewBag.Kind = "daily"; ViewBag.From = d.ToString("yyyy-MM-dd"); ViewBag.To = d.ToString("yyyy-MM-dd");
        return View("Report", await _reports.DailyAsync(d));
    }

    [HttpGet]
    public async Task<IActionResult> Financial(DateTime? from, DateTime? to)
    {
        var f = from ?? DateTime.Today.AddDays(-29); var t = to ?? DateTime.Today;
        ViewBag.Kind = "financial"; ViewBag.From = f.ToString("yyyy-MM-dd"); ViewBag.To = t.ToString("yyyy-MM-dd");
        return View("Report", await _reports.FinancialAsync(f, t));
    }

    [HttpGet]
    public async Task<IActionResult> Hardware()
    {
        ViewBag.Kind = "hardware";
        return View("Report", await _reports.HardwareAsync());
    }

    /// <summary>FR-27: /Reports/Export?kind=daily&amp;format=xlsx|pdf&amp;from=...&amp;to=...</summary>
    [HttpGet]
    public async Task<IActionResult> Export(string kind, string format, DateTime? from, DateTime? to)
    {
        var f = from ?? DateTime.Today; var t = to ?? f;
        var report = kind switch
        {
            "daily" => await _reports.DailyAsync(f),
            "financial" => await _reports.FinancialAsync(from ?? DateTime.Today.AddDays(-29), to ?? DateTime.Today),
            "hardware" => await _reports.HardwareAsync(),
            _ => null
        };
        if (report == null) return NotFound();

        var name = $"{kind}-report-{DateTime.Now:yyyyMMdd-HHmm}";
        return format == "pdf"
            ? File(_export.ToPdf(report), "application/pdf", name + ".pdf")
            : File(_export.ToExcel(report), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", name + ".xlsx");
    }

    /// <summary>NFR Audit: today's audit log (sessions, payments, device status changes...).</summary>
    [HttpGet]
    public IActionResult Audit([FromServices] IWebHostEnvironment env)
        => View(FileAuditService.ReadRecent(Path.Combine(env.ContentRootPath, "logs")).ToList());
}
