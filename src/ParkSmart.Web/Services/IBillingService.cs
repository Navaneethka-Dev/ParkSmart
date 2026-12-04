using ParkSmart.Web.Events;
using ParkSmart.Web.Models;

namespace ParkSmart.Web.Services;

public interface IBillingService : IVehicleEventHandler
{
    Task<Payment> GenerateBillAsync(
        int bookingId,
        DateTime entryTimeUtc,
        DateTime exitTimeUtc,
        bool isMonthlyPassRequested,
        CancellationToken ct = default);

    Task<Payment?> MarkPaidAsync(int paymentId, PaymentMethod method, CancellationToken ct = default);
}
