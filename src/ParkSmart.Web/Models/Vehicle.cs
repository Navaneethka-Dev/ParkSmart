using System.ComponentModel.DataAnnotations;

namespace ParkSmart.Web.Models;

/// <summary>
/// Represents a vehicle registered by a user for parking reservations.
/// </summary>
public class Vehicle
{
    public int Id { get; set; }

    [Required]
    public string UserId { get; set; } = string.Empty;
    public ApplicationUser? User { get; set; }

    [Required]
    [MaxLength(20)]
    [Display(Name = "Vehicle Number")]
    public string VehicleNumber { get; set; } = string.Empty;

    [Display(Name = "Vehicle Type")]
    public VehicleType VehicleType { get; set; } = VehicleType.Sedan;

    [Required]
    [MaxLength(100)]
    [Display(Name = "Vehicle Model")]
    public string VehicleModel { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<Booking> Bookings { get; set; } = new List<Booking>();
}

