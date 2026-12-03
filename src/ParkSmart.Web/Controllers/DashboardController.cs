using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ParkSmart.Web.Data;
using ParkSmart.Web.Models;
using ParkSmart.Web.ViewModels;

namespace ParkSmart.Web.Controllers;

[Authorize]
public class DashboardController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public DashboardController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
            return Challenge();

        var bookings = await _db.Bookings
            .Include(b => b.ParkingSlot!)
                .ThenInclude(s => s.ParkingLocation)
            .Include(b => b.Vehicle)
            .Where(b => b.UserId == user.Id)
            .OrderByDescending(b => b.CreatedAt)
            .AsNoTracking()
            .ToListAsync(ct);

        var vehicleCount = await _db.Vehicles.CountAsync(v => v.UserId == user.Id, ct);

        var model = new UserDashboardViewModel
        {
            FullName = user.FullName,
            TotalBookings = bookings.Count,
            ActiveOrConfirmedBookings = bookings.Count(b => b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Active),
            CompletedBookings = bookings.Count(b => b.Status == BookingStatus.Completed),
            CancelledBookings = bookings.Count(b => b.Status == BookingStatus.Cancelled),
            RegisteredVehicles = vehicleCount,
            UpcomingBookings = bookings
                .Where(b => b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Active)
                .OrderBy(b => b.StartTime)
                .Take(5)
                .ToList(),
            RecentBookings = bookings.Take(6).ToList()
        };

        return View(model);
    }
}

