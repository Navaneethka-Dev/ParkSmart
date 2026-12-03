using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ParkSmart.Web.Data;
using ParkSmart.Web.Models;
using ParkSmart.Web.ViewModels;

namespace ParkSmart.Web.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _db;

    public HomeController(ApplicationDbContext db)
    {
        _db = db;
    }

    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var locations = await _db.ParkingLocations
            .Where(l => l.IsActive)
            .Include(l => l.Slots)
            .OrderBy(l => l.Id)
            .AsNoTracking()
            .ToListAsync(ct);

        var totalSlots = locations.Sum(l => l.Slots.Count);
        var availableSlots = locations.Sum(l => l.Slots.Count(s => s.Status == SlotStatus.Available));
        var totalBookings = await _db.Bookings.CountAsync(ct);

        var model = new HomeViewModel
        {
            TotalLocations = locations.Count,
            TotalSlots = totalSlots,
            AvailableSlots = availableSlots,
            TotalBookings = totalBookings,
            FeaturedLocations = locations.Take(4).Select(l => new LocationCardItem
            {
                Id = l.Id,
                Name = l.Name,
                Address = l.Address,
                Description = l.Description,
                ParkingType = l.ParkingType,
                OperatingHours = l.OperatingHours,
                PricePerHour = l.PricePerHour,
                Facilities = l.Facilities,
                TotalSlots = l.Slots.Count,
                AvailableSlots = l.Slots.Count(s => s.Status == SlotStatus.Available),
                MaintenanceSlots = l.Slots.Count(s => s.Status == SlotStatus.Maintenance)
            }).ToList()
        };

        return View(model);
    }

    public IActionResult Privacy() => View();

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public new IActionResult StatusCode(int code)
    {
        ViewBag.StatusCode = code;
        return View("StatusCode");
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
