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
public class BookingsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IBookingService _bookingService;
    private readonly IFeatureManager _featureManager;

    public BookingsController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        IBookingService bookingService,
        IFeatureManager featureManager)
    {
        _db = db;
        _userManager = userManager;
        _bookingService = bookingService;
        _featureManager = featureManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? status, string? search, CancellationToken ct)
    {
        var userId = _userManager.GetUserId(User)!;
        var query = _db.Bookings
            .Include(b => b.ParkingSlot!)
                .ThenInclude(s => s.ParkingLocation)
            .Include(b => b.Vehicle)
            .Where(b => b.UserId == userId)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<BookingStatus>(status, true, out var parsedStatus))
        {
            query = query.Where(b => b.Status == parsedStatus);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLower();
            query = query.Where(b =>
                b.BookingReference.ToLower().Contains(term) ||
                b.ParkingSlot!.SlotNumber.ToLower().Contains(term) ||
                b.ParkingSlot!.ParkingLocation!.Name.ToLower().Contains(term) ||
                b.Vehicle!.VehicleNumber.ToLower().Contains(term));
        }

        var bookings = await query
            .OrderByDescending(b => b.CreatedAt)
            .ToListAsync(ct);

        return View(new BookingListViewModel
        {
            StatusFilter = status,
            Search = search,
            Bookings = bookings
        });
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? locationId, int? slotId, DateTime? start, DateTime? end, CancellationToken ct)
    {
        if (!locationId.HasValue && !slotId.HasValue)
            return RedirectToAction("Index", "Locations");

        ParkingSlot? selectedSlot = null;
        if (slotId.HasValue)
        {
            selectedSlot = await _db.ParkingSlots
                .Include(s => s.ParkingLocation)
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == slotId.Value, ct);

            if (selectedSlot is null || selectedSlot.ParkingLocation is null || !selectedSlot.ParkingLocation.IsActive)
                return NotFound();

            locationId = selectedSlot.ParkingLocationId;
        }

        var location = await _db.ParkingLocations
            .Include(l => l.Slots.OrderBy(s => s.SlotNumber))
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == locationId!.Value && l.IsActive, ct);

        if (location is null)
            return NotFound();

        var defaultStart = DateTime.UtcNow.AddMinutes(30);
        defaultStart = new DateTime(defaultStart.Year, defaultStart.Month, defaultStart.Day, defaultStart.Hour, (defaultStart.Minute / 15) * 15, 0, DateTimeKind.Utc);
        var startTime = start ?? defaultStart;
        var endTime = end.HasValue && end.Value > startTime ? end.Value : startTime.AddHours(2);

        if (selectedSlot is null)
        {
            selectedSlot = location.Slots.FirstOrDefault(s => s.Status == SlotStatus.Available)
                           ?? location.Slots.FirstOrDefault();
        }

        if (selectedSlot is null)
        {
            TempData["ErrorMessage"] = "No parking slots are configured at this location yet.";
            return RedirectToAction("Details", "Locations", new { id = location.Id });
        }

        var userId = _userManager.GetUserId(User)!;
        var vehicles = await _db.Vehicles
            .Where(v => v.UserId == userId)
            .OrderBy(v => v.VehicleNumber)
            .AsNoTracking()
            .ToListAsync(ct);

        var vm = new CreateBookingViewModel
        {
            ParkingLocationId = location.Id,
            ParkingSlotId = selectedSlot.Id,
            VehicleId = vehicles.FirstOrDefault()?.Id,
            UseNewVehicle = vehicles.Count == 0,
            StartTimeLocal = startTime,
            EndTimeLocal = endTime,
            LocationName = location.Name,
            LocationAddress = location.Address,
            SlotNumber = selectedSlot.SlotNumber,
            FloorOrZone = selectedSlot.FloorOrZone,
            SlotType = selectedSlot.SlotType,
            HourlyRate = selectedSlot.PricePerHourOverride ?? location.PricePerHour,
            MonthlyPassesEnabled = await _featureManager.IsEnabledAsync("MonthlyPasses"),
            UserVehicles = vehicles,
            AvailableSlots = location.Slots.Select(s => new SlotGridItem
            {
                Id = s.Id,
                SlotNumber = s.SlotNumber,
                FloorOrZone = s.FloorOrZone,
                SlotType = s.SlotType,
                BaseStatus = s.Status,
                EffectivePrice = s.PricePerHourOverride ?? location.PricePerHour
            }).ToList()
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateBookingViewModel model, CancellationToken ct)
    {
        var userId = _userManager.GetUserId(User)!;

        if (model.UseNewVehicle)
        {
            if (string.IsNullOrWhiteSpace(model.NewVehicleNumber))
                ModelState.AddModelError(nameof(model.NewVehicleNumber), "Please enter your vehicle registration number.");
            if (string.IsNullOrWhiteSpace(model.NewVehicleModel))
                ModelState.AddModelError(nameof(model.NewVehicleModel), "Please enter your vehicle model.");
        }
        else if (!model.VehicleId.HasValue || model.VehicleId.Value <= 0)
        {
            ModelState.AddModelError(nameof(model.VehicleId), "Please select a registered vehicle or add a new one.");
        }

        if (!ModelState.IsValid)
        {
            await PopulateBookingContextAsync(model, userId, ct);
            return View(model);
        }

        int vehicleId;
        if (model.UseNewVehicle)
        {
            var normalizedPlate = model.NewVehicleNumber!.Trim().ToUpperInvariant();
            var existingVehicle = await _db.Vehicles
                .FirstOrDefaultAsync(v => v.UserId == userId && v.VehicleNumber == normalizedPlate, ct);

            if (existingVehicle is not null)
            {
                vehicleId = existingVehicle.Id;
            }
            else
            {
                var newVehicle = new Vehicle
                {
                    UserId = userId,
                    VehicleNumber = normalizedPlate,
                    VehicleType = model.NewVehicleType,
                    VehicleModel = model.NewVehicleModel!.Trim()
                };
                _db.Vehicles.Add(newVehicle);
                await _db.SaveChangesAsync(ct);
                vehicleId = newVehicle.Id;
            }
        }
        else
        {
            vehicleId = model.VehicleId!.Value;
        }

        var startUtc = DateTime.SpecifyKind(
            model.StartTimeLocal.AddMinutes(model.ClientTimezoneOffsetMinutes),
            DateTimeKind.Utc);
        var endUtc = DateTime.SpecifyKind(
            model.EndTimeLocal.AddMinutes(model.ClientTimezoneOffsetMinutes),
            DateTimeKind.Utc);

        var result = await _bookingService.CreateBookingAsync(
            new CreateBookingInput(model.ParkingSlotId, vehicleId, startUtc, endUtc, model.Notes, model.IsMonthlyPass),
            userId,
            ct);

        if (!result.Succeeded || result.Booking is null)
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "Unable to complete booking.");
            await PopulateBookingContextAsync(model, userId, ct);
            return View(model);
        }

        TempData["SuccessMessage"] = $"Booking {result.Booking.BookingReference} confirmed!";
        return RedirectToAction(nameof(Confirmation), new { id = result.Booking.Id });
    }

    [HttpGet]
    public async Task<IActionResult> Confirmation(int id, CancellationToken ct)
    {
        var userId = _userManager.GetUserId(User)!;
        var isAdmin = User.IsInRole(DbSeeder.AdminRole);

        var booking = await _db.Bookings
            .Include(b => b.User)
            .Include(b => b.Vehicle)
            .Include(b => b.EntryExitLog)
            .Include(b => b.Payment)
            .Include(b => b.ParkingSlot!)
                .ThenInclude(s => s.ParkingLocation)
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == id, ct);

        if (booking is null)
            return NotFound();

        if (!isAdmin && !User.IsInRole(DbSeeder.OperatorRole) && booking.UserId != userId)
            return Forbid();

        return View(booking);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        var userId = _userManager.GetUserId(User)!;
        var isAdmin = User.IsInRole(DbSeeder.AdminRole);

        var booking = await _db.Bookings
            .Include(b => b.User)
            .Include(b => b.Vehicle)
            .Include(b => b.EntryExitLog)
            .Include(b => b.Payment)
            .Include(b => b.ParkingSlot!)
                .ThenInclude(s => s.ParkingLocation)
            .AsNoTracking()
            .FirstOrDefaultAsync(b => b.Id == id, ct);

        if (booking is null)
            return NotFound();

        if (!isAdmin && !User.IsInRole(DbSeeder.OperatorRole) && booking.UserId != userId)
            return Forbid();

        return View(booking);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, string? returnUrl, CancellationToken ct)
    {
        var userId = _userManager.GetUserId(User)!;
        var isAdmin = User.IsInRole(DbSeeder.AdminRole);

        var result = await _bookingService.CancelBookingAsync(id, userId, isAdmin, ct);
        if (result.Succeeded)
        {
            TempData["SuccessMessage"] = $"Booking {result.Booking?.BookingReference} has been cancelled.";
        }
        else
        {
            TempData["ErrorMessage"] = result.ErrorMessage ?? "Could not cancel booking.";
        }

        if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            return Redirect(returnUrl);

        return RedirectToAction(nameof(Index));
    }

    private async Task PopulateBookingContextAsync(CreateBookingViewModel model, string userId, CancellationToken ct)
    {
        var slot = await _db.ParkingSlots
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == model.ParkingSlotId, ct);

        var locationId = slot?.ParkingLocationId ?? model.ParkingLocationId;
        var location = await _db.ParkingLocations
            .Include(l => l.Slots.OrderBy(x => x.SlotNumber))
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == locationId, ct);

        if (location is not null)
        {
            var activeSlot = slot ?? location.Slots.FirstOrDefault(s => s.Id == model.ParkingSlotId);
            model.ParkingLocationId = location.Id;
            model.LocationName = location.Name;
            model.LocationAddress = location.Address;
            if (activeSlot is not null)
            {
                model.SlotNumber = activeSlot.SlotNumber;
                model.FloorOrZone = activeSlot.FloorOrZone;
                model.SlotType = activeSlot.SlotType;
                model.HourlyRate = activeSlot.PricePerHourOverride ?? location.PricePerHour;
            }
            model.AvailableSlots = location.Slots.Select(s => new SlotGridItem
            {
                Id = s.Id,
                SlotNumber = s.SlotNumber,
                FloorOrZone = s.FloorOrZone,
                SlotType = s.SlotType,
                BaseStatus = s.Status,
                EffectivePrice = s.PricePerHourOverride ?? location.PricePerHour
            }).ToList();
        }

        model.MonthlyPassesEnabled = await _featureManager.IsEnabledAsync("MonthlyPasses");
        model.UserVehicles = await _db.Vehicles
            .Where(v => v.UserId == userId)
            .OrderBy(v => v.VehicleNumber)
            .AsNoTracking()
            .ToListAsync(ct);
    }
}

