using ParkSmart.Web.Models;

namespace ParkSmart.Web.Services;

public record AgentBookingRequest(
    string Destination,
    DateTime StartTimeUtc,
    DateTime EndTimeUtc,
    int VehicleId,
    SlotType? PreferredSlotType = null,
    bool IsMonthlyPass = false,
    bool AutoBook = true);

public record AgentCandidateSlot(
    int LocationId,
    string LocationName,
    string LocationAddress,
    double DistanceScoreKm,
    int SlotId,
    string SlotNumber,
    string FloorOrZone,
    SlotType SlotType,
    decimal HourlyRate,
    decimal EstimatedAmount,
    bool FreeCountFromCache);

public record AgentBookingResult(
    bool Succeeded,
    string Summary,
    AgentCandidateSlot? SelectedCandidate = null,
    Booking? ConfirmedBooking = null,
    IReadOnlyList<AgentCandidateSlot>? AlternativeCandidates = null);

public interface IAgentBookingService
{
    Task<AgentBookingResult> FindAndBookAsync(AgentBookingRequest request, string userId, CancellationToken ct = default);
}
