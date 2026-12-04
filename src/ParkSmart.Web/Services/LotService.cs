using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using ParkSmart.Web.Data;
using ParkSmart.Web.Models;

namespace ParkSmart.Web.Services;

/// <summary>
/// Provides lot discovery, distance scoring, and Redis/IDistributedCache-backed free-slot caching.
/// </summary>
public class LotService : ILotService
{
    private const string CacheKeyPrefix = "parksmart:freeslots:";
    private readonly ApplicationDbContext _db;
    private readonly IDistributedCache _cache;
    private readonly ILogger<LotService> _logger;

    public LotService(ApplicationDbContext db, IDistributedCache cache, ILogger<LotService> logger)
    {
        _db = db;
        _cache = cache;
        _logger = logger;
    }

    public async Task<List<ParkingLocation>> SearchLotsAsync(string? query, ParkingType? type, decimal? maxPrice, CancellationToken ct = default)
    {
        var q = _db.ParkingLocations
            .Where(l => l.IsActive)
            .Include(l => l.Slots)
            .Include(l => l.Levels)
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim().ToLower();
            q = q.Where(l =>
                l.Name.ToLower().Contains(term) ||
                l.Address.ToLower().Contains(term) ||
                l.Facilities.ToLower().Contains(term) ||
                l.AreaKeywords.ToLower().Contains(term));
        }

        if (type.HasValue)
        {
            q = q.Where(l => l.ParkingType == type.Value);
        }

        if (maxPrice.HasValue && maxPrice.Value > 0)
        {
            q = q.Where(l => l.PricePerHour <= maxPrice.Value);
        }

        return await q.OrderBy(l => l.Name).ToListAsync(ct);
    }

    public async Task<CachedFreeSlotInfo> GetFreeSlotCountAsync(int locationId, CancellationToken ct = default)
    {
        var key = $"{CacheKeyPrefix}{locationId}";
        try
        {
            var cached = await _cache.GetAsync(key, ct);
            if (cached is not null && int.TryParse(Encoding.UTF8.GetString(cached), out var count))
            {
                return new CachedFreeSlotInfo(locationId, count, FromCache: true);
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Distributed cache read failed for location {LocationId}; falling back to database.", locationId);
        }

        var dbCount = await _db.ParkingSlots
            .CountAsync(s => s.ParkingLocationId == locationId && s.Status == SlotStatus.Available, ct);

        try
        {
            var bytes = Encoding.UTF8.GetBytes(dbCount.ToString());
            await _cache.SetAsync(
                key,
                bytes,
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60) },
                ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Distributed cache write failed for location {LocationId}.", locationId);
        }

        return new CachedFreeSlotInfo(locationId, dbCount, FromCache: false);
    }

    public async Task InvalidateFreeSlotCacheAsync(int locationId, CancellationToken ct = default)
    {
        try
        {
            await _cache.RemoveAsync($"{CacheKeyPrefix}{locationId}", ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Distributed cache invalidation failed for location {LocationId}.", locationId);
        }
    }

    public double CalculateDistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        const double EarthRadiusKm = 6371.0;
        var dLat = ToRadians(lat2 - lat1);
        var dLon = ToRadians(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                + Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2))
                * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return Math.Round(EarthRadiusKm * c, 2);
    }

    private static double ToRadians(double deg) => deg * (Math.PI / 180.0);
}
