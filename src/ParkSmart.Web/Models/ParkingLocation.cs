using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ParkSmart.Web.Models;

/// <summary>
/// Represents a physical parking lot/facility managed in ParkSmart.
/// </summary>
public class ParkingLocation
{
    public int Id { get; set; }

    [Required]
    [MaxLength(150)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(300)]
    public string Address { get; set; } = string.Empty;

    [Required]
    [MaxLength(1000)]
    public string Description { get; set; } = string.Empty;

    public ParkingType ParkingType { get; set; } = ParkingType.MultiLevel;

    [Required]
    [MaxLength(100)]
    public string OperatingHours { get; set; } = "24/7";

    [Range(1, 2000)]
    public int TotalSlots { get; set; }

    [Range(1, 10000)]
    [Column(TypeName = "decimal(10,2)")]
    public decimal PricePerHour { get; set; }

    [MaxLength(500)]
    public string Facilities { get; set; } = "CCTV, 24/7 Security";

    [MaxLength(300)]
    public string AreaKeywords { get; set; } = string.Empty;

    public double Latitude { get; set; } = 11.0168;

    public double Longitude { get; set; } = 76.9558;

    [MaxLength(450)]
    public string? OperatorUserId { get; set; }
    public ApplicationUser? OperatorUser { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Level> Levels { get; set; } = new List<Level>();
    public ICollection<ParkingSlot> Slots { get; set; } = new List<ParkingSlot>();
}
