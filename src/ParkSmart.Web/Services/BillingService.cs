using System.Security.Cryptography;
using Microsoft.EntityFrameworkCore;
using Microsoft.FeatureManagement;
using ParkSmart.Web.Data;
using ParkSmart.Web.Events;
using ParkSmart.Web.Models;

namespace ParkSmart.Web.Services;

/// <summary>
/// Generates duration-based parking bills upon VehicleExited events, using a SQL Server stored procedure
/// when running on SQL Server and a matching transactional calculation on SQLite.
/// </summary>
public class BillingService : IBillingService
{
    private readonly ApplicationDbContext _db;
    private readonly IFeatureManager _featureManager;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<BillingService> _logger;

    public BillingService(
        ApplicationDbContext db,
        IFeatureManager featureManager,
        TimeProvider? timeProvider = null,
        ILogger<BillingService>? logger = null)
    {
        _db = db;
        _featureManager = featureManager;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _logger = logger ?? Microsoft.Extensions.Logging.Abstractions.NullLogger<BillingService>.Instance;
    }

    public async Task HandleAsync(VehicleExitedEvent domainEvent, CancellationToken ct = default)
    {
        await GenerateBillAsync(
            domainEvent.BookingId,
            domainEvent.EntryTimeUtc,
            domainEvent.ExitTimeUtc,
            domainEvent.IsMonthlyPass,
            ct);
    }

    public async Task<Payment> GenerateBillAsync(
        int bookingId,
        DateTime entryTimeUtc,
        DateTime exitTimeUtc,
        bool isMonthlyPassRequested,
        CancellationToken ct = default)
    {
        var existing = await _db.Payments.FirstOrDefaultAsync(p => p.BookingId == bookingId, ct);
        if (existing is not null)
            return existing;

        var monthlyPassesEnabled = await _featureManager.IsEnabledAsync("MonthlyPasses");
        var applyMonthlyPass = monthlyPassesEnabled && isMonthlyPassRequested;

        if (_db.Database.IsSqlServer())
        {
            await _db.Database.ExecuteSqlInterpolatedAsync(
                $"EXEC dbo.sp_CalculateAndCreateBill @BookingId={bookingId}, @EntryTimeUtc={entryTimeUtc}, @ExitTimeUtc={exitTimeUtc}, @ApplyMonthlyPass={applyMonthlyPass}",
                ct);

            var spPayment = await _db.Payments.FirstOrDefaultAsync(p => p.BookingId == bookingId, ct);
            if (spPayment is not null)
            {
                _logger.LogInformation("Generated bill {Invoice} for booking {BookingId} via SQL stored procedure", spPayment.InvoiceNumber, bookingId);
                return spPayment;
            }
        }

        var booking = await _db.Bookings
            .Include(b => b.ParkingSlot!)
                .ThenInclude(s => s.ParkingLocation)
            .FirstOrDefaultAsync(b => b.Id == bookingId, ct)
            ?? throw new InvalidOperationException($"Booking {bookingId} not found for billing.");

        var effectiveExit = exitTimeUtc > entryTimeUtc ? exitTimeUtc : entryTimeUtc.AddMinutes(30);
        var totalMinutes = (effectiveExit - entryTimeUtc).TotalMinutes;
        var halfHours = Math.Ceiling(totalMinutes / 30.0);
        var billableHours = Math.Max(1.0m, (decimal)halfHours * 0.5m);
        var hourlyRate = booking.HourlyRate > 0 ? booking.HourlyRate : booking.ParkingSlot?.EffectiveHourlyRate ?? 0m;
        var amount = applyMonthlyPass ? 0m : Math.Round(billableHours * hourlyRate, 2, MidpointRounding.AwayFromZero);

        var now = _timeProvider.GetUtcNow().UtcDateTime;
        var payment = new Payment
        {
            InvoiceNumber = GenerateInvoiceNumber(now),
            BookingId = booking.Id,
            UserId = booking.UserId,
            DurationHours = billableHours,
            HourlyRate = hourlyRate,
            Amount = amount,
            IsMonthlyPassApplied = applyMonthlyPass,
            PaymentMethod = applyMonthlyPass ? PaymentMethod.MonthlyPass : PaymentMethod.UPI,
            Status = applyMonthlyPass ? PaymentStatus.Waived : PaymentStatus.Pending,
            CalculationSource = "BillingService",
            GeneratedAtUtc = now,
            PaidAtUtc = applyMonthlyPass ? now : null
        };

        _db.Payments.Add(payment);
        await _db.SaveChangesAsync(ct);

        _logger.LogInformation("Generated bill {Invoice} (₹{Amount}) for booking {BookingId} on VehicleExited", payment.InvoiceNumber, payment.Amount, bookingId);
        return payment;
    }

    public async Task<Payment?> MarkPaidAsync(int paymentId, PaymentMethod method, CancellationToken ct = default)
    {
        var payment = await _db.Payments.FirstOrDefaultAsync(p => p.Id == paymentId, ct);
        if (payment is null)
            return null;

        payment.PaymentMethod = method;
        payment.Status = PaymentStatus.Paid;
        payment.PaidAtUtc = _timeProvider.GetUtcNow().UtcDateTime;
        await _db.SaveChangesAsync(ct);
        return payment;
    }

    private static string GenerateInvoiceNumber(DateTime nowUtc)
    {
        const string alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        Span<char> suffix = stackalloc char[6];
        for (int i = 0; i < suffix.Length; i++)
        {
            suffix[i] = alphabet[RandomNumberGenerator.GetInt32(alphabet.Length)];
        }
        return $"INV-{nowUtc:yyyyMMdd}-{new string(suffix)}";
    }
}
