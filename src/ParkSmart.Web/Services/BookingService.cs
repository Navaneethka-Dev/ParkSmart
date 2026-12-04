using System.Data;
using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.FeatureManagement;
using ParkSmart.Web.Data;
using ParkSmart.Web.Models;

namespace ParkSmart.Web.Services;

/// <summary>
/// Handles slot availability checks, fee calculation, transactional booking creation, and cancellation.
/// </summary>
public class BookingService : IBookingService
{
    private static readonly SemaphoreSlim SqliteBookingLock = new(1, 1);
    private readonly ApplicationDbContext _db;
    private readonly TimeProvider _timeProvider;
    private readonly ILotService? _lotService;
    private readonly IFeatureManager? _featureManager;

    public BookingService(
        ApplicationDbContext db,
        TimeProvider? timeProvider = null,
        ILotService? lotService = null,
        IFeatureManager? featureManager = null)
    {
        _db = db;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _lotService = lotService;
        _featureManager = featureManager;
    }

    public (decimal BillableHours, decimal EstimatedAmount) CalculateFee(decimal hourlyRate, DateTime startTimeUtc, DateTime endTimeUtc)
    {
        if (hourlyRate < 0)
            throw new ArgumentOutOfRangeException(nameof(hourlyRate), "Hourly rate cannot be negative.");
        if (endTimeUtc <= startTimeUtc)
            throw new ArgumentException("End time must be after start time.");

        var totalMinutes = (endTimeUtc - startTimeUtc).TotalMinutes;
        var halfHours = Math.Ceiling(totalMinutes / 30.0);
        var billableHours = Math.Max(1.0m, (decimal)halfHours * 0.5m);
        var estimatedAmount = Math.Round(billableHours * hourlyRate, 2, MidpointRounding.AwayFromZero);
        return (billableHours, estimatedAmount);
    }

    public async Task<bool> IsSlotAvailableAsync(
        int slotId,
        DateTime startTimeUtc,
        DateTime endTimeUtc,
        int? excludeBookingId = null,
        CancellationToken ct = default)
    {
        if (endTimeUtc <= startTimeUtc)
            return false;

        var slot = await _db.ParkingSlots
            .Include(s => s.ParkingLocation)
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == slotId, ct);

        if (slot is null || slot.ParkingLocation is null || !slot.ParkingLocation.IsActive)
            return false;

        if (slot.Status != SlotStatus.Available)
            return false;

        var hasOverlap = await _db.Bookings.AnyAsync(b =>
            b.ParkingSlotId == slotId &&
            (!excludeBookingId.HasValue || b.Id != excludeBookingId.Value) &&
            (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Active) &&
            b.StartTime < endTimeUtc &&
            b.EndTime > startTimeUtc, ct);

        return !hasOverlap;
    }

    public async Task<HashSet<int>> GetUnavailableSlotIdsAsync(
        int locationId,
        DateTime startTimeUtc,
        DateTime endTimeUtc,
        CancellationToken ct = default)
    {
        var nonAvailableByStatus = await _db.ParkingSlots
            .Where(s => s.ParkingLocationId == locationId && s.Status != SlotStatus.Available)
            .Select(s => s.Id)
            .ToListAsync(ct);

        var overlappingIds = await _db.Bookings
            .Where(b =>
                b.ParkingSlot != null &&
                b.ParkingSlot.ParkingLocationId == locationId &&
                (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Active) &&
                b.StartTime < endTimeUtc &&
                b.EndTime > startTimeUtc)
            .Select(b => b.ParkingSlotId)
            .Distinct()
            .ToListAsync(ct);

        var result = nonAvailableByStatus.ToHashSet();
        foreach (var id in overlappingIds)
        {
            result.Add(id);
        }
        return result;
    }

    public async Task<BookingOperationResult> CreateBookingAsync(
        CreateBookingInput input,
        string userId,
        CancellationToken ct = default)
    {
        var nowUtc = _timeProvider.GetUtcNow().UtcDateTime;

        if (input.StartTimeUtc < nowUtc.AddMinutes(-5))
        {
            return new BookingOperationResult(false, "Start time cannot be in the past.");
        }

        if (input.EndTimeUtc <= input.StartTimeUtc)
        {
            return new BookingOperationResult(false, "End time must be later than start time.");
        }

        var duration = input.EndTimeUtc - input.StartTimeUtc;
        if (duration.TotalMinutes < 30)
        {
            return new BookingOperationResult(false, "Minimum booking duration is 30 minutes.");
        }

        if (duration.TotalDays > 30)
        {
            return new BookingOperationResult(false, "Maximum single booking duration is 30 days.");
        }

        var monthlyPassAllowed = _featureManager is not null && await _featureManager.IsEnabledAsync("MonthlyPasses");
        var applyMonthlyPass = input.IsMonthlyPass && monthlyPassAllowed;

        var isSqlite = _db.Database.IsSqlite();
        if (isSqlite)
        {
            await SqliteBookingLock.WaitAsync(ct);
        }

        try
        {
            await using var transaction = isSqlite
                ? await _db.Database.BeginTransactionAsync(ct)
                : await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);

            var vehicle = await _db.Vehicles
                .FirstOrDefaultAsync(v => v.Id == input.VehicleId && v.UserId == userId, ct);

            if (vehicle is null)
            {
                return new BookingOperationResult(false, "Selected vehicle was not found in your account.");
            }

            var slot = await _db.ParkingSlots
                .Include(s => s.ParkingLocation)
                .FirstOrDefaultAsync(s => s.Id == input.ParkingSlotId, ct);

            if (slot is null || slot.ParkingLocation is null || !slot.ParkingLocation.IsActive)
            {
                return new BookingOperationResult(false, "Selected parking slot or location is unavailable.");
            }

            if (slot.Status == SlotStatus.Maintenance)
            {
                return new BookingOperationResult(false, $"Slot {slot.SlotNumber} is currently under maintenance and cannot be booked.");
            }

            if (slot.Status == SlotStatus.Occupied)
            {
                return new BookingOperationResult(false, $"Slot {slot.SlotNumber} is currently marked as occupied.");
            }

            var hasOverlap = await _db.Bookings.AnyAsync(b =>
                b.ParkingSlotId == slot.Id &&
                (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Active) &&
                b.StartTime < input.EndTimeUtc &&
                b.EndTime > input.StartTimeUtc, ct);

            if (hasOverlap)
            {
                return new BookingOperationResult(false, $"Slot {slot.SlotNumber} is already reserved during the selected time window.");
            }

            var hourlyRate = slot.EffectiveHourlyRate;
            var (billableHours, estimatedAmount) = CalculateFee(hourlyRate, input.StartTimeUtc, input.EndTimeUtc);

            var booking = new Booking
            {
                BookingReference = GenerateBookingReference(nowUtc),
                UserId = userId,
                ParkingSlotId = slot.Id,
                VehicleId = vehicle.Id,
                StartTime = input.StartTimeUtc,
                EndTime = input.EndTimeUtc,
                TotalHours = billableHours,
                HourlyRate = hourlyRate,
                EstimatedAmount = applyMonthlyPass ? 0m : estimatedAmount,
                IsMonthlyPass = applyMonthlyPass,
                Status = BookingStatus.Confirmed,
                Notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim(),
                CreatedAt = nowUtc
            };

            _db.Bookings.Add(booking);
            await _db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            if (_lotService is not null)
            {
                await _lotService.InvalidateFreeSlotCacheAsync(slot.ParkingLocationId, ct);
            }

            return new BookingOperationResult(true, null, booking);
        }
        finally
        {
            if (isSqlite)
            {
                SqliteBookingLock.Release();
            }
        }
    }

    public async Task<BookingOperationResult> CancelBookingAsync(
        int bookingId,
        string userId,
        bool isAdmin,
        CancellationToken ct = default)
    {
        var booking = await _db.Bookings
            .Include(b => b.ParkingSlot)
            .FirstOrDefaultAsync(b => b.Id == bookingId, ct);

        if (booking is null)
        {
            return new BookingOperationResult(false, "Booking was not found.");
        }

        if (!isAdmin && booking.UserId != userId)
        {
            return new BookingOperationResult(false, "You are not authorized to cancel this booking.");
        }

        if (booking.Status == BookingStatus.Cancelled)
        {
            return new BookingOperationResult(false, "This booking is already cancelled.");
        }

        if (booking.Status == BookingStatus.Completed)
        {
            return new BookingOperationResult(false, "Completed bookings cannot be cancelled.");
        }

        if (!isAdmin && booking.Status == BookingStatus.Active)
        {
            return new BookingOperationResult(false, "Active in-progress bookings cannot be self-cancelled. Please contact support or an administrator.");
        }

        booking.Status = BookingStatus.Cancelled;
        booking.CancelledAt = _timeProvider.GetUtcNow().UtcDateTime;
        booking.ConcurrencyStamp = Guid.NewGuid();

        await _db.SaveChangesAsync(ct);

        if (_lotService is not null && booking.ParkingSlot is not null)
        {
            await _lotService.InvalidateFreeSlotCacheAsync(booking.ParkingSlot.ParkingLocationId, ct);
        }

        return new BookingOperationResult(true, null, booking);
    }

    private static string GenerateBookingReference(DateTime nowUtc)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        Span<char> suffix = stackalloc char[6];
        for (int i = 0; i < suffix.Length; i++)
        {
            suffix[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
        }
        return $"PK-{nowUtc:yyyyMMdd}-{new string(suffix)}";
    }
}
