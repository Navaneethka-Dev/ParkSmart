namespace ParkSmart.Web.Events;

/// <summary>
/// Domain event raised whenever a parked vehicle checks out of a parking bay.
/// </summary>
public sealed record VehicleExitedEvent(
    int BookingId,
    int EntryExitLogId,
    int ParkingSlotId,
    int ParkingLocationId,
    int VehicleId,
    string DriverUserId,
    DateTime EntryTimeUtc,
    DateTime ExitTimeUtc,
    bool IsMonthlyPass,
    string? OperatorUserId);

public interface IVehicleEventHandler
{
    Task HandleAsync(VehicleExitedEvent domainEvent, CancellationToken ct = default);
}

public interface IVehicleEventPublisher
{
    Task PublishVehicleExitedAsync(VehicleExitedEvent domainEvent, CancellationToken ct = default);
}

public sealed class VehicleEventPublisher : IVehicleEventPublisher
{
    private readonly IEnumerable<IVehicleEventHandler> _handlers;

    public VehicleEventPublisher(IEnumerable<IVehicleEventHandler> handlers)
    {
        _handlers = handlers;
    }

    public async Task PublishVehicleExitedAsync(VehicleExitedEvent domainEvent, CancellationToken ct = default)
    {
        foreach (var handler in _handlers)
        {
            await handler.HandleAsync(domainEvent, ct);
        }
    }
}
