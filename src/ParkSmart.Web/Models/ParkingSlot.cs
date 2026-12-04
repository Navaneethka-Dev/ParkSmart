using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ParkSmart.Web.Models;

/// <summary>
/// Represents an individual parking bay within a parking location and level.
/// </summary>
public class ParkingSlot
{
    public int Id { get; set; }

    [Required]
    public int ParkingLocationId { get; set; }
    public ParkingLocation? ParkingLocation { get; set; }

    public int? LevelId { get; set; }
    public Level? Level { get; set; }

    [Required]
    [MaxLength(20)]
    public string SlotNumber { get; set; } = string.Empty;

    [Required]
    [MaxLength(40)]
    public string FloorOrZone { get; set; } = "Level 1 - Zone A";

    public SlotType SlotType { get; set; } = SlotType.Standard;

    public SlotStatus Status { get; set; } = SlotStatus.Available;

    [Column(TypeName = "decimal(10,2)")]
    public decimal? PricePerHourOverride { get; set; }

    [MaxLength(250)]
    public string? Notes { get; set; }

    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();

    [NotMapped]
    public decimal EffectiveHourlyRate => PricePerHourOverride ?? ParkingLocation?.PricePerHour ?? 0m;
}
