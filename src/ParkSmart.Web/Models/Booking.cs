using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ParkSmart.Web.Models;

/// <summary>
/// Represents a time-bound parking slot reservation for a specific user and vehicle.
/// </summary>
public class Booking
{
    public int Id { get; set; }

    [Required]
    [MaxLength(30)]
    public string BookingReference { get; set; } = string.Empty;

    [Required]
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser? User { get; set; }

    [Required]
    public int ParkingSlotId { get; set; }
    public ParkingSlot? ParkingSlot { get; set; }

    [Required]
    public int VehicleId { get; set; }
    public Vehicle? Vehicle { get; set; }

    [Required]
    public DateTime StartTime { get; set; }

    [Required]
    public DateTime EndTime { get; set; }

    [Column(TypeName = "decimal(8,2)")]
    public decimal TotalHours { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal HourlyRate { get; set; }

    [Column(TypeName = "decimal(10,2)")]
    public decimal EstimatedAmount { get; set; }

    public bool IsMonthlyPass { get; set; }

    public BookingStatus Status { get; set; } = BookingStatus.Confirmed;

    [MaxLength(300)]
    public string? Notes { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? CancelledAt { get; set; }

    [ConcurrencyCheck]
    public Guid ConcurrencyStamp { get; set; } = Guid.NewGuid();

    public EntryExitLog? EntryExitLog { get; set; }
    public Payment? Payment { get; set; }
}
