using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ParkSmart.Web.Data;
using ParkSmart.Web.Models;
using ParkSmart.Web.Services;
using ParkSmart.Web.ViewModels;

namespace ParkSmart.Web.Controllers;

public class LocationsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IBookingService _bookingService;

    public LocationsController(ApplicationDbContext db, IBookingService bookingService)
    {
        _db = db;
        _bookingService = bookingService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? query, ParkingType? type, decimal? maxPrice, CancellationToken ct)
    {
        var locationsQuery = _db.ParkingLocations
            .Where(l => l.IsActive)
            .Include(l => l.Slots)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim().ToLower();
            locationsQuery = locationsQuery.Where(l =>
                l.Name.ToLower().Contains(term) ||
                l.Address.ToLower().Contains(term) ||
                l.Facilities.ToLower().Contains(term));
        }

        if (type.HasValue)
        {
            locationsQuery = locationsQuery.Where(l => l.ParkingType == type.Value);
        }

        if (maxPrice.HasValue && maxPrice.Value > 0)
        {
            locationsQuery = locationsQuery.Where(l => l.PricePerHour <= maxPrice.Value);
        }

        var items = await locationsQuery
            .OrderBy(l => l.Name)
            .Select(l => new LocationCardItem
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
            })
            .ToListAsync(ct);

        return View(new LocationListViewModel
        {
            SearchQuery = query,
            ParkingType = type,
            MaxPrice = maxPrice,
            Locations = items
        });
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, DateTime? start, DateTime? end, CancellationToken ct)
    {
        var location = await _db.ParkingLocations
            .Include(l => l.Slots.OrderBy(s => s.SlotNumber))
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == id && l.IsActive, ct);

        if (location is null)
            return NotFound();

        var defaultStart = DateTime.UtcNow.AddMinutes(30);
        // Round to next 15-minute mark for clean UX
        defaultStart = new DateTime(defaultStart.Year, defaultStart.Month, defaultStart.Day, defaultStart.Hour, (defaultStart.Minute / 15) * 15, 0, DateTimeKind.Utc);
        var startUtc = start.HasValue ? DateTime.SpecifyKind(start.Value, DateTimeKind.Utc) : defaultStart;
        var endUtc = end.HasValue && end.Value > startUtc
            ? DateTime.SpecifyKind(end.Value, DateTimeKind.Utc)
            : startUtc.AddHours(2);

        var unavailableIds = await _bookingService.GetUnavailableSlotIdsAsync(id, startUtc, endUtc, ct);

        var slotItems = location.Slots.Select(s => new SlotGridItem
        {
            Id = s.Id,
            SlotNumber = s.SlotNumber,
            FloorOrZone = s.FloorOrZone,
            SlotType = s.SlotType,
            BaseStatus = s.Status,
            IsReservedForWindow = unavailableIds.Contains(s.Id) && s.Status == SlotStatus.Available,
            EffectivePrice = s.PricePerHourOverride ?? location.PricePerHour,
            Notes = s.Notes
        }).ToList();

        var grouped = slotItems
            .GroupBy(s => s.FloorOrZone)
            .OrderBy(g => g.Key)
            .ToDictionary(g => g.Key, g => g.ToList());

        return View(new LocationDetailsViewModel
        {
            Location = location,
            FilterStartLocal = startUtc,
            FilterEndLocal = endUtc,
            AvailableCount = slotItems.Count(s => s.VisualState == "Available"),
            ReservedCount = slotItems.Count(s => s.VisualState == "Reserved"),
            MaintenanceCount = slotItems.Count(s => s.VisualState == "Maintenance"),
            SlotsByZone = grouped
        });
    }
}

