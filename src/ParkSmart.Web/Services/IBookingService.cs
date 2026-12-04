using ParkSmart.Web.Models;

namespace ParkSmart.Web.Services;

public record CreateBookingInput(
    int ParkingSlotId,
    int VehicleId,
    DateTime StartTimeUtc,
    DateTime EndTimeUtc,
    string? Notes,
    bool IsMonthlyPass = false);

public record BookingOperationResult(
    bool Succeeded,
    string? ErrorMessage = null,
    Booking? Booking = null);

public interface IBookingService
{
    (decimal BillableHours, decimal EstimatedAmount) CalculateFee(decimal hourlyRate, DateTime startTimeUtc, DateTime endTimeUtc);

    Task<bool> IsSlotAvailableAsync(int slotId, DateTime startTimeUtc, DateTime endTimeUtc, int? excludeBookingId = null, CancellationToken ct = default);

    Task<HashSet<int>> GetUnavailableSlotIdsAsync(int locationId, DateTime startTimeUtc, DateTime endTimeUtc, CancellationToken ct = default);

    Task<BookingOperationResult> CreateBookingAsync(CreateBookingInput input, string userId, CancellationToken ct = default);

    Task<BookingOperationResult> CancelBookingAsync(int bookingId, string userId, bool isAdmin, CancellationToken ct = default);
}
