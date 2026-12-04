using ParkSmart.Web.Models;

namespace ParkSmart.Web.Services;

public record CachedFreeSlotInfo(int LocationId, int FreeSlots, bool FromCache);

public interface ILotService
{
    Task<List<ParkingLocation>> SearchLotsAsync(string? query, ParkingType? type, decimal? maxPrice, CancellationToken ct = default);

    Task<CachedFreeSlotInfo> GetFreeSlotCountAsync(int locationId, CancellationToken ct = default);

    Task InvalidateFreeSlotCacheAsync(int locationId, CancellationToken ct = default);

    double CalculateDistanceKm(double lat1, double lon1, double lat2, double lon2);
}
