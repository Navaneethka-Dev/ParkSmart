using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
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
    private readonly ILotService _lotService;
    private readonly IAgentBookingService _agentService;
    private readonly UserManager<ApplicationUser> _userManager;

    public ParkingApiController(
        ApplicationDbContext db,
        IBookingService bookingService,
        ILotService lotService,
        IAgentBookingService agentService,
        UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _bookingService = bookingService;
        _lotService = lotService;
        _agentService = agentService;
        _userManager = userManager;
    }

    [HttpGet("locations")]
    public async Task<IActionResult> GetLocations([FromQuery] string? query, CancellationToken ct)
    {
        var lots = await _lotService.SearchLotsAsync(query, null, null, ct);
        var results = new List<object>(lots.Count);

        foreach (var l in lots)
        {
            var free = await _lotService.GetFreeSlotCountAsync(l.Id, ct);
            results.Add(new
            {
                l.Id,
                l.Name,
                l.Address,
                ParkingType = l.ParkingType.ToString(),
                l.OperatingHours,
                l.PricePerHour,
                TotalSlots = l.Slots.Count,
                AvailableSlots = free.FreeSlots,
                FreeCountFromCache = free.FromCache
            });
        }

        return Ok(results);
    }

    [HttpGet("lots/{id:int}/free-slots")]
    public async Task<IActionResult> GetCachedFreeSlots(int id, CancellationToken ct)
    {
        var exists = await _db.ParkingLocations.AnyAsync(l => l.Id == id && l.IsActive, ct);
        if (!exists)
            return NotFound(new { error = "Parking location not found." });

        var info = await _lotService.GetFreeSlotCountAsync(id, ct);
        return Ok(info);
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
            s.LevelId,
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

    [Authorize]
    [HttpPost("agent/book")]
    public async Task<IActionResult> AgentBook([FromBody] AgentBookingRequest request, CancellationToken ct)
    {
        var userId = _userManager.GetUserId(User);
        if (string.IsNullOrEmpty(userId))
            return Unauthorized();

        var result = await _agentService.FindAndBookAsync(request, userId, ct);
        if (!result.Succeeded)
            return BadRequest(result);

        return Ok(result);
    }
}
