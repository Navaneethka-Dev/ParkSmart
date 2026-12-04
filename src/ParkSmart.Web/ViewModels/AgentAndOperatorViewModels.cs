using System.ComponentModel.DataAnnotations;
using ParkSmart.Web.Models;
using ParkSmart.Web.Services;

namespace ParkSmart.Web.ViewModels;

public class OperatorDashboardViewModel
{
    public string OperatorName { get; set; } = string.Empty;
    public List<ParkingLocation> AssignedLots { get; set; } = new();
    public List<Booking> ConfirmedQueue { get; set; } = new();
    public List<Booking> ActiveParked { get; set; } = new();
    public List<EntryExitLog> RecentLogs { get; set; } = new();
    public List<Payment> RecentPayments { get; set; } = new();
    public decimal TotalCollectedRevenue { get; set; }
    public int PendingBillsCount { get; set; }
}

public class AgentBookingViewModel
{
    [Required(ErrorMessage = "Enter a destination or landmark.")]
    [MaxLength(150)]
    [Display(Name = "Destination")]
    public string Destination { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Arrival Date & Time")]
    public DateTime StartTimeLocal { get; set; }

    [Required]
    [Display(Name = "Departure Date & Time")]
    public DateTime EndTimeLocal { get; set; }

    public int ClientTimezoneOffsetMinutes { get; set; }

    [Required(ErrorMessage = "Please select or add a vehicle.")]
    [Display(Name = "Vehicle")]
    public int VehicleId { get; set; }

    [Display(Name = "Preferred Slot Type")]
    public SlotType? PreferredSlotType { get; set; }

    [Display(Name = "Use Monthly Pass")]
    public bool IsMonthlyPass { get; set; }

    public bool MonthlyPassesEnabled { get; set; }

    public bool AutoBook { get; set; } = true;

    public List<Vehicle> UserVehicles { get; set; } = new();
    public AgentBookingResult? Result { get; set; }
}
