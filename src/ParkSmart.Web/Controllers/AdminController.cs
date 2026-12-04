using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ParkSmart.Web.Data;
using ParkSmart.Web.Models;
using ParkSmart.Web.Services;
using ParkSmart.Web.ViewModels;

namespace ParkSmart.Web.Controllers;

[Authorize(Roles = DbSeeder.AdminRole)]
public class AdminController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly ILotService _lotService;

    public AdminController(ApplicationDbContext db, UserManager<ApplicationUser> userManager, ILotService lotService)
    {
        _db = db;
        _userManager = userManager;
        _lotService = lotService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var locations = await _db.ParkingLocations
            .Include(l => l.Slots)
            .AsNoTracking()
            .ToListAsync(ct);

        var allBookings = await _db.Bookings
            .Include(b => b.User)
            .Include(b => b.Vehicle)
            .Include(b => b.ParkingSlot!)
                .ThenInclude(s => s.ParkingLocation)
            .OrderByDescending(b => b.CreatedAt)
            .AsNoTracking()
            .ToListAsync(ct);

        var paidBookings = allBookings.Where(b => b.Status != BookingStatus.Cancelled).ToList();

        var model = new AdminDashboardViewModel
        {
            TotalUsers = await _db.Users.CountAsync(ct),
            TotalLocations = locations.Count,
            TotalSlots = locations.Sum(l => l.Slots.Count),
            AvailableSlots = locations.Sum(l => l.Slots.Count(s => s.Status == SlotStatus.Available)),
            ReservedOrOccupiedSlots = locations.Sum(l => l.Slots.Count(s => s.Status == SlotStatus.Occupied)),
            MaintenanceSlots = locations.Sum(l => l.Slots.Count(s => s.Status == SlotStatus.Maintenance)),
            TotalBookings = allBookings.Count,
            ConfirmedBookings = allBookings.Count(b => b.Status == BookingStatus.Confirmed),
            ActiveBookings = allBookings.Count(b => b.Status == BookingStatus.Active),
            CompletedBookings = allBookings.Count(b => b.Status == BookingStatus.Completed),
            CancelledBookings = allBookings.Count(b => b.Status == BookingStatus.Cancelled),
            TotalRevenue = paidBookings.Sum(b => b.EstimatedAmount),
            RecentBookings = allBookings.Take(8).ToList(),
            LocationSummaries = locations.Select(l =>
            {
                var locBookings = paidBookings.Where(b => b.ParkingSlot?.ParkingLocationId == l.Id).ToList();
                return new LocationRevenueSummary
                {
                    LocationId = l.Id,
                    LocationName = l.Name,
                    TotalSlots = l.Slots.Count,
                    BookingCount = locBookings.Count,
                    Revenue = locBookings.Sum(b => b.EstimatedAmount)
                };
            }).OrderByDescending(x => x.Revenue).ToList()
        };

        return View(model);
    }

    #region Locations Management

    [HttpGet]
    public async Task<IActionResult> Locations(CancellationToken ct)
    {
        var locations = await _db.ParkingLocations
            .Include(l => l.Slots)
            .OrderBy(l => l.Name)
            .AsNoTracking()
            .ToListAsync(ct);

        return View(locations);
    }

    [HttpGet]
    public IActionResult CreateLocation() => View(new ParkingLocation());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateLocation(ParkingLocation model, string slotPrefix = "P", bool autoGenerateSlots = true, CancellationToken ct = default)
    {
        if (!ModelState.IsValid)
            return View(model);

        var location = new ParkingLocation
        {
            Name = model.Name.Trim(),
            Address = model.Address.Trim(),
            Description = model.Description.Trim(),
            ParkingType = model.ParkingType,
            OperatingHours = model.OperatingHours.Trim(),
            TotalSlots = model.TotalSlots,
            PricePerHour = model.PricePerHour,
            Facilities = string.IsNullOrWhiteSpace(model.Facilities) ? "CCTV, 24/7 Security" : model.Facilities.Trim(),
            IsActive = model.IsActive
        };

        if (autoGenerateSlots && model.TotalSlots > 0)
        {
            var prefix = string.IsNullOrWhiteSpace(slotPrefix) ? "P" : slotPrefix.Trim().ToUpperInvariant();
            var count = Math.Min(model.TotalSlots, 100);
            for (int i = 1; i <= count; i++)
            {
                location.Slots.Add(new ParkingSlot
                {
                    SlotNumber = $"{prefix}-{i:D2}",
                    FloorOrZone = i <= Math.Ceiling(count / 2.0) ? "Level 1 - Zone A" : "Level 2 - Zone B",
                    SlotType = SlotType.Standard,
                    Status = SlotStatus.Available
                });
            }
        }

        _db.ParkingLocations.Add(location);
        await _db.SaveChangesAsync(ct);
        TempData["SuccessMessage"] = $"Parking location '{location.Name}' created with {location.Slots.Count} slots.";
        return RedirectToAction(nameof(Locations));
    }

    [HttpGet]
    public async Task<IActionResult> EditLocation(int id, CancellationToken ct)
    {
        var location = await _db.ParkingLocations.FindAsync([id], ct);
        if (location is null)
            return NotFound();

        return View(location);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditLocation(int id, ParkingLocation model, CancellationToken ct)
    {
        var location = await _db.ParkingLocations.FindAsync([id], ct);
        if (location is null)
            return NotFound();

        if (!ModelState.IsValid)
            return View(model);

        location.Name = model.Name.Trim();
        location.Address = model.Address.Trim();
        location.Description = model.Description.Trim();
        location.ParkingType = model.ParkingType;
        location.OperatingHours = model.OperatingHours.Trim();
        location.TotalSlots = model.TotalSlots;
        location.PricePerHour = model.PricePerHour;
        location.Facilities = model.Facilities.Trim();
        location.IsActive = model.IsActive;

        await _db.SaveChangesAsync(ct);
        TempData["SuccessMessage"] = $"Updated location '{location.Name}'.";
        return RedirectToAction(nameof(Locations));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleLocationActive(int id, CancellationToken ct)
    {
        var location = await _db.ParkingLocations.FindAsync([id], ct);
        if (location is null)
            return NotFound();

        location.IsActive = !location.IsActive;
        await _db.SaveChangesAsync(ct);
        TempData["SuccessMessage"] = $"Location '{location.Name}' is now {(location.IsActive ? "Active" : "Inactive")}.";
        return RedirectToAction(nameof(Locations));
    }

    #endregion

    #region Slots Management

    [HttpGet]
    public async Task<IActionResult> Slots(int locationId, CancellationToken ct)
    {
        var location = await _db.ParkingLocations
            .Include(l => l.Slots.OrderBy(s => s.SlotNumber))
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == locationId, ct);

        if (location is null)
            return NotFound();

        return View(new AdminSlotsManageViewModel
        {
            Location = location,
            Slots = location.Slots.ToList()
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateSlot(int locationId, string slotNumber, string floorOrZone, SlotType slotType, SlotStatus status, decimal? pricePerHourOverride, string? notes, CancellationToken ct)
    {
        var location = await _db.ParkingLocations.Include(l => l.Slots).FirstOrDefaultAsync(l => l.Id == locationId, ct);
        if (location is null)
            return NotFound();

        var normalized = (slotNumber ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            TempData["ErrorMessage"] = "Slot number is required.";
            return RedirectToAction(nameof(Slots), new { locationId });
        }

        if (location.Slots.Any(s => s.SlotNumber.Equals(normalized, StringComparison.OrdinalIgnoreCase)))
        {
            TempData["ErrorMessage"] = $"Slot {normalized} already exists at {location.Name}.";
            return RedirectToAction(nameof(Slots), new { locationId });
        }

        location.Slots.Add(new ParkingSlot
        {
            ParkingLocationId = locationId,
            SlotNumber = normalized,
            FloorOrZone = string.IsNullOrWhiteSpace(floorOrZone) ? "Level 1 - Zone A" : floorOrZone.Trim(),
            SlotType = slotType,
            Status = status,
            PricePerHourOverride = pricePerHourOverride,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim()
        });
        location.TotalSlots = location.Slots.Count;

        await _db.SaveChangesAsync(ct);
        TempData["SuccessMessage"] = $"Slot {normalized} added.";
        return RedirectToAction(nameof(Slots), new { locationId });
    }

    [HttpGet]
    public async Task<IActionResult> EditSlot(int id, CancellationToken ct)
    {
        var slot = await _db.ParkingSlots.Include(s => s.ParkingLocation).FirstOrDefaultAsync(s => s.Id == id, ct);
        if (slot is null)
            return NotFound();

        return View(slot);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditSlot(int id, ParkingSlot model, CancellationToken ct)
    {
        var slot = await _db.ParkingSlots.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (slot is null)
            return NotFound();

        var normalized = (model.SlotNumber ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalized))
        {
            ModelState.AddModelError(nameof(ParkingSlot.SlotNumber), "Slot number is required.");
        }

        var duplicate = await _db.ParkingSlots.AnyAsync(
            s => s.ParkingLocationId == slot.ParkingLocationId && s.Id != id && s.SlotNumber == normalized, ct);
        if (duplicate)
        {
            ModelState.AddModelError(nameof(ParkingSlot.SlotNumber), "Slot number already exists in this location.");
        }

        if (!ModelState.IsValid)
        {
            model.ParkingLocation = await _db.ParkingLocations.AsNoTracking().FirstOrDefaultAsync(l => l.Id == slot.ParkingLocationId, ct);
            return View(model);
        }

        slot.SlotNumber = normalized;
        slot.FloorOrZone = model.FloorOrZone.Trim();
        slot.SlotType = model.SlotType;
        slot.Status = model.Status;
        slot.PricePerHourOverride = model.PricePerHourOverride;
        slot.Notes = string.IsNullOrWhiteSpace(model.Notes) ? null : model.Notes.Trim();

        await _db.SaveChangesAsync(ct);
        TempData["SuccessMessage"] = $"Slot {slot.SlotNumber} updated.";
        return RedirectToAction(nameof(Slots), new { locationId = slot.ParkingLocationId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateSlotStatus(int id, SlotStatus status, CancellationToken ct)
    {
        var slot = await _db.ParkingSlots.FirstOrDefaultAsync(s => s.Id == id, ct);
        if (slot is null)
            return NotFound();

        slot.Status = status;
        await _db.SaveChangesAsync(ct);
        await _lotService.InvalidateFreeSlotCacheAsync(slot.ParkingLocationId, ct);
        TempData["SuccessMessage"] = $"Slot {slot.SlotNumber} status changed to {status}.";
        return RedirectToAction(nameof(Slots), new { locationId = slot.ParkingLocationId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSlot(int id, CancellationToken ct)
    {
        var slot = await _db.ParkingSlots.Include(s => s.ParkingLocation).FirstOrDefaultAsync(s => s.Id == id, ct);
        if (slot is null)
            return NotFound();

        var hasBookings = await _db.Bookings.AnyAsync(b => b.ParkingSlotId == id, ct);
        if (hasBookings)
        {
            TempData["ErrorMessage"] = $"Slot {slot.SlotNumber} has booking history and cannot be deleted. Set it to Maintenance instead.";
            return RedirectToAction(nameof(Slots), new { locationId = slot.ParkingLocationId });
        }

        var locationId = slot.ParkingLocationId;
        _db.ParkingSlots.Remove(slot);
        await _db.SaveChangesAsync(ct);

        if (slot.ParkingLocation is not null)
        {
            slot.ParkingLocation.TotalSlots = await _db.ParkingSlots.CountAsync(s => s.ParkingLocationId == locationId, ct);
            await _db.SaveChangesAsync(ct);
        }

        TempData["SuccessMessage"] = $"Slot {slot.SlotNumber} deleted.";
        return RedirectToAction(nameof(Slots), new { locationId });
    }

    #endregion

    #region Bookings & Users Management

    [HttpGet]
    public async Task<IActionResult> Bookings(string? search, BookingStatus? status, int? locationId, CancellationToken ct)
    {
        var query = _db.Bookings
            .Include(b => b.User)
            .Include(b => b.Vehicle)
            .Include(b => b.ParkingSlot!)
                .ThenInclude(s => s.ParkingLocation)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(b =>
                b.BookingReference.ToLower().Contains(term) ||
                b.User!.FullName.ToLower().Contains(term) ||
                b.User!.Email!.ToLower().Contains(term) ||
                b.Vehicle!.VehicleNumber.ToLower().Contains(term) ||
                b.ParkingSlot!.SlotNumber.ToLower().Contains(term));
        }

        if (status.HasValue)
        {
            query = query.Where(b => b.Status == status.Value);
        }

        if (locationId.HasValue)
        {
            query = query.Where(b => b.ParkingSlot!.ParkingLocationId == locationId.Value);
        }

        var vm = new AdminBookingsFilterViewModel
        {
            Search = search,
            Status = status,
            LocationId = locationId,
            Locations = await _db.ParkingLocations.OrderBy(l => l.Name).AsNoTracking().ToListAsync(ct),
            Bookings = await query.OrderByDescending(b => b.CreatedAt).ToListAsync(ct)
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateBookingStatus(int id, BookingStatus status, CancellationToken ct)
    {
        var booking = await _db.Bookings.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (booking is null)
            return NotFound();

        booking.Status = status;
        if (status == BookingStatus.Cancelled && !booking.CancelledAt.HasValue)
        {
            booking.CancelledAt = DateTime.UtcNow;
        }
        booking.ConcurrencyStamp = Guid.NewGuid();
        await _db.SaveChangesAsync(ct);

        TempData["SuccessMessage"] = $"Booking {booking.BookingReference} marked as {status}.";
        return RedirectToAction(nameof(Bookings));
    }

    [HttpGet]
    public async Task<IActionResult> Users(CancellationToken ct)
    {
        var users = await _db.Users.OrderByDescending(u => u.CreatedAt).ToListAsync(ct);
        var items = new List<AdminUserItem>();

        foreach (var u in users)
        {
            var roles = await _userManager.GetRolesAsync(u);
            var vehicleCount = await _db.Vehicles.CountAsync(v => v.UserId == u.Id, ct);
            var bookingCount = await _db.Bookings.CountAsync(b => b.UserId == u.Id, ct);
            items.Add(new AdminUserItem
            {
                Id = u.Id,
                FullName = u.FullName,
                Email = u.Email ?? string.Empty,
                PhoneNumber = u.PhoneNumber,
                CreatedAt = u.CreatedAt,
                Roles = roles,
                VehicleCount = vehicleCount,
                BookingCount = bookingCount,
                IsLockedOut = u.LockoutEnd.HasValue && u.LockoutEnd > DateTimeOffset.UtcNow
            });
        }

        return View(items);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleUserLock(string id, CancellationToken ct)
    {
        var currentAdminId = _userManager.GetUserId(User);
        if (id == currentAdminId)
        {
            TempData["ErrorMessage"] = "You cannot lock your own administrator account.";
            return RedirectToAction(nameof(Users));
        }

        var user = await _userManager.FindByIdAsync(id);
        if (user is null)
            return NotFound();

        var isLocked = user.LockoutEnd.HasValue && user.LockoutEnd > DateTimeOffset.UtcNow;
        if (isLocked)
        {
            await _userManager.SetLockoutEndDateAsync(user, null);
            TempData["SuccessMessage"] = $"Unlocked user {user.Email}.";
        }
        else
        {
            await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddYears(10));
            TempData["SuccessMessage"] = $"Locked user {user.Email}.";
        }

        return RedirectToAction(nameof(Users));
    }

    #endregion
}

