using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ParkSmart.Web.Models;

/// <summary>
/// Represents a duration-based parking bill/payment generated upon vehicle exit.
/// </summary>
public class Payment
{
    public int Id { get; set; }

    [Required]
    [MaxLength(36)]
    public string InvoiceNumber { get; set; } = string.Empty;

    [Required]
    public int BookingId { get; set; }
    public Booking? Booking { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser? User { get; set; }

    [Column(TypeName = "decimal(8,2)")]
    public decimal DurationHours { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal HourlyRate { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal Amount { get; set; }

    public bool IsMonthlyPassApplied { get; set; }

    public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.UPI;

    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

    [Required]
    [MaxLength(40)]
    public string CalculationSource { get; set; } = "BillingService";

    public DateTime GeneratedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? PaidAtUtc { get; set; }
}
