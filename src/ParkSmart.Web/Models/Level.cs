using System.ComponentModel.DataAnnotations;

namespace ParkSmart.Web.Models;

/// <summary>
/// Represents a floor or zone level inside a parking lot.
/// </summary>
public class Level
{
    public int Id { get; set; }

    [Required]
    public int ParkingLocationId { get; set; }
    public ParkingLocation? ParkingLocation { get; set; }

    [Required]
    [MaxLength(60)]
    public string Name { get; set; } = string.Empty;

    [Required]
    [MaxLength(40)]
    public string ZoneCode { get; set; } = string.Empty;

    public int DisplayOrder { get; set; } = 1;

    [MaxLength(200)]
    public string? Description { get; set; }

    public ICollection<ParkingSlot> Slots { get; set; } = new List<ParkingSlot>();
}
