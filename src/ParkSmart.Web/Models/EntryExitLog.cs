using System.ComponentModel.DataAnnotations;

namespace ParkSmart.Web.Models;

/// <summary>
/// Records vehicle gate check-in and check-out events for a booking.
/// </summary>
public class EntryExitLog
{
    public int Id { get; set; }

    [Required]
    public int BookingId { get; set; }
    public Booking? Booking { get; set; }

    [Required]
    public int ParkingSlotId { get; set; }
    public ParkingSlot? ParkingSlot { get; set; }

    [Required]
    public int VehicleId { get; set; }
    public Vehicle? Vehicle { get; set; }

    [MaxLength(450)]
    public string? OperatorUserId { get; set; }
    public ApplicationUser? OperatorUser { get; set; }

    [Required]
    public DateTime EntryTimeUtc { get; set; }

    public DateTime? ExitTimeUtc { get; set; }

    [Required]
    [MaxLength(30)]
    public string GateCode { get; set; } = "GATE-1";

    public EntryExitStatus Status { get; set; } = EntryExitStatus.CheckedIn;

    [MaxLength(300)]
    public string? Remarks { get; set; }
}
