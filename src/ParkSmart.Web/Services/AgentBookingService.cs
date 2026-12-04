using Microsoft.EntityFrameworkCore;
using ParkSmart.Web.Data;
using ParkSmart.Web.Models;

namespace ParkSmart.Web.Services;

/// <summary>
/// M4 Autonomous Booking Agent: resolves a natural-language destination and time window,
/// ranks nearby parking lots by proximity and cached free-slot availability, picks an optimal slot,
/// and optionally executes the transactional reservation.
/// </summary>
public class AgentBookingService : IAgentBookingService
{
    private static readonly (string Keyword, double Lat, double Lon)[] LandmarkDirectory =
    [
        ("skct", 10.9381, 76.9355),
        ("kovaipudur", 10.9381, 76.9355),
        ("college", 10.9381, 76.9355),
        ("brookefields", 11.0086, 76.9597),
        ("mall", 11.0086, 76.9597),
        ("rs puram", 11.0086, 76.9597),
        ("railway", 10.9974, 76.9669),
        ("station", 10.9974, 76.9669),
        ("junction", 10.9974, 76.9669),
        ("gandhipuram", 11.0168, 76.9674),
        ("tidel", 11.0322, 77.0188),
        ("peelamedu", 11.0310, 77.0250),
        ("it park", 11.0322, 77.0188),
        ("airport", 11.0300, 77.0434),
        ("flight", 11.0300, 77.0434),
        ("avinashi", 11.0300, 77.0434)
    ];

    private readonly ApplicationDbContext _db;
    private readonly ILotService _lotService;
    private readonly IBookingService _bookingService;

    public AgentBookingService(
        ApplicationDbContext db,
        ILotService lotService,
        IBookingService bookingService)
    {
        _db = db;
        _lotService = lotService;
        _bookingService = bookingService;
    }

    public async Task<AgentBookingResult> FindAndBookAsync(
        AgentBookingRequest request,
        string userId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.Destination))
            return new AgentBookingResult(false, "Please specify a destination (e.g., Airport, SKCT, Brookefields Mall, TIDEL Park, or Railway Station).");

        if (request.EndTimeUtc <= request.StartTimeUtc)
            return new AgentBookingResult(false, "End time must be after start time.");

        var normalizedDest = request.Destination.Trim().ToLowerInvariant();
        var tokens = normalizedDest.Split([' ', ',', '.', '-'], StringSplitOptions.RemoveEmptyEntries);

        var landmark = LandmarkDirectory.FirstOrDefault(l => normalizedDest.Contains(l.Keyword));
        var targetLat = landmark.Keyword is not null ? landmark.Lat : 11.0168;
        var targetLon = landmark.Keyword is not null ? landmark.Lon : 76.9558;

        var locations = await _db.ParkingLocations
            .Where(l => l.IsActive)
            .Include(l => l.Slots.OrderBy(s => s.SlotNumber))
            .AsNoTracking()
            .ToListAsync(ct);

        if (locations.Count == 0)
            return new AgentBookingResult(false, "No active parking locations are available.");

        var scoredLots = locations.Select(l =>
        {
            var haystack = $"{l.Name} {l.Address} {l.AreaKeywords} {l.Facilities}".ToLowerInvariant();
            var keywordHits = tokens.Count(t => t.Length >= 2 && haystack.Contains(t));
            var distanceKm = _lotService.CalculateDistanceKm(targetLat, targetLon, l.Latitude, l.Longitude);
            // Lower composite score = better match (reward keyword hits heavily)
            var score = distanceKm - (keywordHits * 8.0);
            return (Location: l, DistanceKm: distanceKm, KeywordHits: keywordHits, Score: score);
        })
        .OrderBy(x => x.Score)
        .ThenBy(x => x.Location.PricePerHour)
        .ToList();

        var candidates = new List<AgentCandidateSlot>();

        foreach (var item in scoredLots)
        {
            var cachedFree = await _lotService.GetFreeSlotCountAsync(item.Location.Id, ct);
            var unavailableIds = await _bookingService.GetUnavailableSlotIdsAsync(
                item.Location.Id, request.StartTimeUtc, request.EndTimeUtc, ct);

            var availableSlots = item.Location.Slots
                .Where(s => s.Status == SlotStatus.Available && !unavailableIds.Contains(s.Id))
                .ToList();

            if (availableSlots.Count == 0)
                continue;

            var chosen = (request.PreferredSlotType.HasValue
                ? availableSlots.FirstOrDefault(s => s.SlotType == request.PreferredSlotType.Value)
                : null) ?? availableSlots.First();

            var rate = chosen.PricePerHourOverride ?? item.Location.PricePerHour;
            var (_, estAmount) = _bookingService.CalculateFee(rate, request.StartTimeUtc, request.EndTimeUtc);

            candidates.Add(new AgentCandidateSlot(
                item.Location.Id,
                item.Location.Name,
                item.Location.Address,
                item.DistanceKm,
                chosen.Id,
                chosen.SlotNumber,
                chosen.FloorOrZone,
                chosen.SlotType,
                rate,
                request.IsMonthlyPass ? 0m : estAmount,
                cachedFree.FromCache));
        }

        if (candidates.Count == 0)
            return new AgentBookingResult(false, $"No available slots matched '{request.Destination}' for the selected time window.");

        var best = candidates.First();
        var alternatives = candidates.Skip(1).Take(3).ToList();

        if (!request.AutoBook)
        {
            return new AgentBookingResult(
                true,
                $"Agent found slot {best.SlotNumber} at {best.LocationName} (~{best.DistanceScoreKm} km from target destination).",
                best,
                null,
                alternatives);
        }

        var bookingResult = await _bookingService.CreateBookingAsync(
            new CreateBookingInput(
                best.SlotId,
                request.VehicleId,
                request.StartTimeUtc,
                request.EndTimeUtc,
                $"Booked by ParkSmart AI Agent for destination: {request.Destination.Trim()}",
                request.IsMonthlyPass),
            userId,
            ct);

        if (!bookingResult.Succeeded || bookingResult.Booking is null)
        {
            return new AgentBookingResult(
                false,
                bookingResult.ErrorMessage ?? "Agent found a candidate slot, but booking confirmation failed.",
                best,
                null,
                alternatives);
        }

        return new AgentBookingResult(
            true,
            $"Agent located slot {best.SlotNumber} at {best.LocationName} (~{best.DistanceScoreKm} km away) and confirmed booking {bookingResult.Booking.BookingReference}.",
            best,
            bookingResult.Booking,
            alternatives);
    }
}
