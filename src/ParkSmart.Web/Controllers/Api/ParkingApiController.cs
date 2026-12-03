using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ParkSmart.Web.Data;
using ParkSmart.Web.Models;
using ParkSmart.Web.Services;

namespace ParkSmart.Web.Controllers.Api;

[ApiController]
[Route("api")]
public class ParkingApiController : ControllerBase
{
    private readonly ApplicationDbContext _db;
    private readonly IBookingService _bookingService;

    public ParkingApiController(ApplicationDbContext db, IBookingService bookingService)
    {
        _db = db;
        _bookingService = bookingService;
    }

    [HttpGet("locations")]
    public async Task<IActionResult> GetLocations([FromQuery] string? query, CancellationToken ct)
    {
        var q = _db.ParkingLocations
            .Where(l => l.IsActive)
            .Include(l => l.Slots)
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim().ToLower();
            q = q.Where(l => l.Name.ToLower().Contains(term) || l.Address.ToLower().Contains(term));
        }

        var items = await q.Select(l => new
        {
            l.Id,
            l.Name,
            l.Address,
            ParkingType = l.ParkingType.ToString(),
            l.OperatingHours,
            l.PricePerHour,
            TotalSlots = l.Slots.Count,
            AvailableSlots = l.Slots.Count(s => s.Status == SlotStatus.Available)
        }).ToListAsync(ct);

        return Ok(items);
    }

    [HttpGet("locations/{id:int}/slots")]
    public async Task<IActionResult> GetLocationSlots(int id, [FromQuery] DateTime? start, [FromQuery] DateTime? end, CancellationToken ct)
    {
        var location = await _db.ParkingLocations
            .Include(l => l.Slots)
            .AsNoTracking()
            .FirstOrDefaultAsync(l => l.Id == id && l.IsActive, ct);

        if (location is null)
            return NotFound(new { error = "Parking location not found." });

        HashSet<int> unavailable = new();
        if (start.HasValue && end.HasValue && end.Value > start.Value)
        {
            unavailable = await _bookingService.GetUnavailableSlotIdsAsync(
                id,
                DateTime.SpecifyKind(start.Value, DateTimeKind.Utc),
                DateTime.SpecifyKind(end.Value, DateTimeKind.Utc),
                ct);
        }

        var slots = location.Slots.OrderBy(s => s.SlotNumber).Select(s => new
        {
            s.Id,
            s.SlotNumber,
            s.FloorOrZone,
            SlotType = s.SlotType.ToString(),
            Status = s.Status.ToString(),
            IsAvailableForWindow = s.Status == SlotStatus.Available && !unavailable.Contains(s.Id),
            HourlyRate = s.PricePerHourOverride ?? location.PricePerHour
        });

        return Ok(slots);
    }

    [HttpGet("bookings/estimate")]
    public async Task<IActionResult> EstimateFee([FromQuery] int slotId, [FromQuery] DateTime start, [FromQuery] DateTime end, CancellationToken ct)
    {
        if (end <= start)
            return BadRequest(new { error = "End time must be after start time." });

        var slot = await _db.ParkingSlots
            .Include(s => s.ParkingLocation)
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == slotId, ct);

        if (slot is null || slot.ParkingLocation is null)
            return NotFound(new { error = "Slot not found." });

        var startUtc = DateTime.SpecifyKind(start, DateTimeKind.Utc);
        var endUtc = DateTime.SpecifyKind(end, DateTimeKind.Utc);
        var (hours, amount) = _bookingService.CalculateFee(slot.EffectiveHourlyRate, startUtc, endUtc);
        var available = await _bookingService.IsSlotAvailableAsync(slotId, startUtc, endUtc, null, ct);

        return Ok(new
        {
            slotId,
            slotNumber = slot.SlotNumber,
            hourlyRate = slot.EffectiveHourlyRate,
            billableHours = hours,
            estimatedAmount = amount,
            isAvailable = available
        });
    }
}

