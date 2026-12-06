using CyberManagementSystem.Helpers;
using CyberManagementSystem.Models;
using CyberManagementSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CyberManagementSystem.Controllers;

/// <summary>FR-07 hardware inventory and FR-08 maintenance logs (admin).</summary>
[Authorize(Policy = AccessControl.AdminPolicy)]
public class HardwareController : BaseController
{
    private readonly DeviceService _devices;
    public HardwareController(DeviceService devices) { _devices = devices; }

    public async Task<IActionResult> Index() => View(await _devices.GetAllAsync());

    [HttpGet] public IActionResult Create() => View("Form", new Device());

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var d = await _devices.GetAsync(id);
        return d == null ? NotFound() : View("Form", d);
    }

    [HttpPost]
    public async Task<IActionResult> Save([Bind("DeviceId,Name,Type")] Device device)
    {
        if (!ModelState.IsValid) return View("Form", device);
        var ok = await TryAsync(() => _devices.SaveAsync(device, CurrentUserId), "Device saved.");
        return ok ? RedirectToAction(nameof(Index)) : View("Form", device);
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id)
    {
        await TryAsync(() => _devices.DeleteAsync(id, CurrentUserId), "Device deleted.");
        return RedirectToAction(nameof(Index));
    }

    // ----- Maintenance logs -----
    public async Task<IActionResult> Logs(int? deviceId)
    {
        ViewBag.Devices = await _devices.GetAllAsync();
        ViewBag.DeviceId = deviceId;
        return View(await _devices.GetLogsAsync(deviceId));
    }

    [HttpPost]
    public async Task<IActionResult> AddLog(int deviceId, DateTime logDate, string notes)
    {
        await TryAsync(() => _devices.AddLogAsync(deviceId, logDate, notes, CurrentUserId), "Maintenance entry added.");
        return RedirectToAction(nameof(Logs), new { deviceId });
    }

    [HttpPost]
    public async Task<IActionResult> DeleteLog(int logId, int? deviceId)
    {
        await TryAsync(() => _devices.DeleteLogAsync(logId, CurrentUserId), "Entry deleted.");
        return RedirectToAction(nameof(Logs), new { deviceId });
    }
}
