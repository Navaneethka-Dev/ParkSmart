using System.ComponentModel.DataAnnotations;
using ParkSmart.Web.Models;

namespace ParkSmart.Web.ViewModels;

public class CreateBookingViewModel
{
    [Required]
    public int ParkingLocationId { get; set; }

    [Required(ErrorMessage = "Please select a parking slot.")]
    [Display(Name = "Parking Slot")]
    public int ParkingSlotId { get; set; }

    [Display(Name = "Registered Vehicle")]
    public int? VehicleId { get; set; }

    public bool UseNewVehicle { get; set; }

    [MaxLength(20)]
    [Display(Name = "Vehicle Number")]
    public string? NewVehicleNumber { get; set; }

    [Display(Name = "Vehicle Type")]
    public VehicleType NewVehicleType { get; set; } = VehicleType.Sedan;

    [MaxLength(100)]
    [Display(Name = "Vehicle Model")]
    public string? NewVehicleModel { get; set; }

    [Required]
    [Display(Name = "Start Date & Time")]
    public DateTime StartTimeLocal { get; set; }

    [Required]
    [Display(Name = "End Date & Time")]
    public DateTime EndTimeLocal { get; set; }

    /// <summary>
    /// Browser timezone offset in minutes (UTC - Local, matching JS Date.getTimezoneOffset()).
    /// </summary>
    public int ClientTimezoneOffsetMinutes { get; set; }

    [MaxLength(300)]
    [Display(Name = "Notes (Optional)")]
    public string? Notes { get; set; }

    // Display context
    public string LocationName { get; set; } = string.Empty;
    public string LocationAddress { get; set; } = string.Empty;
    public string SlotNumber { get; set; } = string.Empty;
    public string FloorOrZone { get; set; } = string.Empty;
    public SlotType SlotType { get; set; }
    public decimal HourlyRate { get; set; }

    public List<Vehicle> UserVehicles { get; set; } = new();
    public List<SlotGridItem> AvailableSlots { get; set; } = new();
}

public class BookingListViewModel
{
    public string? StatusFilter { get; set; }
    public string? Search { get; set; }
    public List<Booking> Bookings { get; set; } = new();
}

