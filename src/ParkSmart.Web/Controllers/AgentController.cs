using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.FeatureManagement;
using ParkSmart.Web.Data;
using ParkSmart.Web.Models;
using ParkSmart.Web.Services;
using ParkSmart.Web.ViewModels;

namespace ParkSmart.Web.Controllers;

[Authorize]
public class AgentController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAgentBookingService _agentService;
    private readonly IFeatureManager _featureManager;

    public AgentController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        IAgentBookingService agentService,
        IFeatureManager featureManager)
    {
        _db = db;
        _userManager = userManager;
        _agentService = agentService;
        _featureManager = featureManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var userId = _userManager.GetUserId(User)!;
        var vehicles = await _db.Vehicles
            .Where(v => v.UserId == userId)
            .OrderBy(v => v.VehicleNumber)
            .AsNoTracking()
            .ToListAsync(ct);

        var start = DateTime.UtcNow.AddMinutes(30);
        start = new DateTime(start.Year, start.Month, start.Day, start.Hour, (start.Minute / 15) * 15, 0, DateTimeKind.Utc);

        return View(new AgentBookingViewModel
        {
            StartTimeLocal = start,
            EndTimeLocal = start.AddHours(2),
            VehicleId = vehicles.FirstOrDefault()?.Id ?? 0,
            UserVehicles = vehicles,
            MonthlyPassesEnabled = await _featureManager.IsEnabledAsync("MonthlyPasses")
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(AgentBookingViewModel model, CancellationToken ct)
    {
        var userId = _userManager.GetUserId(User)!;
        model.MonthlyPassesEnabled = await _featureManager.IsEnabledAsync("MonthlyPasses");
        model.UserVehicles = await _db.Vehicles
            .Where(v => v.UserId == userId)
            .OrderBy(v => v.VehicleNumber)
            .AsNoTracking()
            .ToListAsync(ct);

        if (!ModelState.IsValid)
            return View(model);

        var startUtc = DateTime.SpecifyKind(model.StartTimeLocal.AddMinutes(model.ClientTimezoneOffsetMinutes), DateTimeKind.Utc);
        var endUtc = DateTime.SpecifyKind(model.EndTimeLocal.AddMinutes(model.ClientTimezoneOffsetMinutes), DateTimeKind.Utc);

        var result = await _agentService.FindAndBookAsync(
            new AgentBookingRequest(
                model.Destination,
                startUtc,
                endUtc,
                model.VehicleId,
                model.PreferredSlotType,
                model.IsMonthlyPass,
                model.AutoBook),
            userId,
            ct);

        model.Result = result;
        if (result.Succeeded && result.ConfirmedBooking is not null)
        {
            TempData["SuccessMessage"] = result.Summary;
        }
        else if (!result.Succeeded)
        {
            ModelState.AddModelError(string.Empty, result.Summary);
        }

        return View(model);
    }
}
