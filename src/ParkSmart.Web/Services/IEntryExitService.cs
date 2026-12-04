using ParkSmart.Web.Models;

namespace ParkSmart.Web.Services;

public record EntryExitResult(bool Succeeded, string? ErrorMessage = null, EntryExitLog? Log = null, Payment? GeneratedPayment = null);

public interface IEntryExitService
{
    Task<EntryExitResult> CheckInAsync(int bookingId, string operatorUserId, string gateCode = "GATE-1", string? remarks = null, CancellationToken ct = default);

    Task<EntryExitResult> CheckOutAsync(int bookingId, string operatorUserId, string? remarks = null, CancellationToken ct = default);
}
