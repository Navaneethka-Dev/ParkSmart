using Microsoft.EntityFrameworkCore;
using ParkSmart.Web.Data;
using ParkSmart.Web.Events;
using ParkSmart.Web.Models;

namespace ParkSmart.Web.Services;

/// <summary>
/// Manages gate check-in/check-out logs and publishes VehicleExited events for automated billing.
/// </summary>
public class EntryExitService : IEntryExitService
{
    private readonly ApplicationDbContext _db;
    private readonly IVehicleEventPublisher _eventPublisher;
    private readonly ILotService _lotService;
    private readonly TimeProvider _timeProvider;

    public EntryExitService(
        ApplicationDbContext db,
        IVehicleEventPublisher eventPublisher,
        ILotService lotService,
        TimeProvider? timeProvider = null)
    {
        _db = db;
        _eventPublisher = eventPublisher;
        _lotService = lotService;
        _timeProvider = timeProvider ?? TimeProvider.System;
    }

    public async Task<EntryExitResult> CheckInAsync(
        int bookingId,
        string operatorUserId,
        string gateCode = "GATE-1",
        string? remarks = null,
        CancellationToken ct = default)
    {
        var booking = await _db.Bookings
            .Include(b => b.ParkingSlot)
            .Include(b => b.EntryExitLog)
            .FirstOrDefaultAsync(b => b.Id == bookingId, ct);

        if (booking is null)
            return new EntryExitResult(false, "Booking not found.");

        if (booking.EntryExitLog is not null)
            return new EntryExitResult(false, "Vehicle is already checked in for this booking.");

        if (booking.Status != BookingStatus.Confirmed)
            return new EntryExitResult(false, $"Only Confirmed bookings can check in (current status: {booking.Status}).");

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var log = new EntryExitLog
        {
            BookingId = booking.Id,
            ParkingSlotId = booking.ParkingSlotId,
            VehicleId = booking.VehicleId,
            OperatorUserId = operatorUserId,
            EntryTimeUtc = now,
            GateCode = string.IsNullOrWhiteSpace(gateCode) ? "GATE-1" : gateCode.Trim().ToUpperInvariant(),
            Status = EntryExitStatus.CheckedIn,
            Remarks = string.IsNullOrWhiteSpace(remarks) ? null : remarks.Trim()
        };

        booking.Status = BookingStatus.Active;
        if (booking.ParkingSlot is not null)
        {
            booking.ParkingSlot.Status = SlotStatus.Occupied;
        }

        _db.EntryExitLogs.Add(log);
        await _db.SaveChangesAsync(ct);

        if (booking.ParkingSlot is not null)
        {
            await _lotService.InvalidateFreeSlotCacheAsync(booking.ParkingSlot.ParkingLocationId, ct);
        }

        return new EntryExitResult(true, null, log);
    }

    public async Task<EntryExitResult> CheckOutAsync(
        int bookingId,
        string operatorUserId,
        string? remarks = null,
        CancellationToken ct = default)
    {
        var booking = await _db.Bookings
            .Include(b => b.ParkingSlot)
            .Include(b => b.EntryExitLog)
            .FirstOrDefaultAsync(b => b.Id == bookingId, ct);

        if (booking is null)
            return new EntryExitResult(false, "Booking not found.");

        if (booking.EntryExitLog is null)
            return new EntryExitResult(false, "Vehicle has not checked in yet.");

        if (booking.EntryExitLog.Status == EntryExitStatus.CheckedOut)
            return new EntryExitResult(false, "Vehicle has already checked out.");

        var exitTime = _timeProvider.GetUtcNow().UtcDateTime;
        booking.EntryExitLog.ExitTimeUtc = exitTime;
        booking.EntryExitLog.Status = EntryExitStatus.CheckedOut;
        if (!string.IsNullOrWhiteSpace(remarks))
        {
            booking.EntryExitLog.Remarks = string.IsNullOrWhiteSpace(booking.EntryExitLog.Remarks)
                ? remarks.Trim()
                : $"{booking.EntryExitLog.Remarks} | Exit: {remarks.Trim()}";
        }

        booking.Status = BookingStatus.Completed;
        var locationId = booking.ParkingSlot?.ParkingLocationId ?? 0;
        if (booking.ParkingSlot is not null && booking.ParkingSlot.Status == SlotStatus.Occupied)
        {
            booking.ParkingSlot.Status = SlotStatus.Available;
        }

        await _db.SaveChangesAsync(ct);

        if (locationId > 0)
        {
            await _lotService.InvalidateFreeSlotCacheAsync(locationId, ct);
        }

        // Raise VehicleExited domain event -> BillingService generates Payment invoice
        await _eventPublisher.PublishVehicleExitedAsync(new VehicleExitedEvent(
            booking.Id,
            booking.EntryExitLog.Id,
            booking.ParkingSlotId,
            locationId,
            booking.VehicleId,
            booking.UserId,
            booking.EntryExitLog.EntryTimeUtc,
            exitTime,
            booking.IsMonthlyPass,
            operatorUserId), ct);

        var payment = await _db.Payments.AsNoTracking().FirstOrDefaultAsync(p => p.BookingId == booking.Id, ct);
        return new EntryExitResult(true, null, booking.EntryExitLog, payment);
    }
}
