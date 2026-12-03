using ParkSmart.Web.Models;

namespace ParkSmart.Web.ViewModels;

public class UserDashboardViewModel
{
    public string FullName { get; set; } = string.Empty;
    public int TotalBookings { get; set; }
    public int ActiveOrConfirmedBookings { get; set; }
    public int CompletedBookings { get; set; }
    public int CancelledBookings { get; set; }
    public int RegisteredVehicles { get; set; }
    public List<Booking> UpcomingBookings { get; set; } = new();
    public List<Booking> RecentBookings { get; set; } = new();
}

public class AdminDashboardViewModel
{
    public int TotalUsers { get; set; }
    public int TotalLocations { get; set; }
    public int TotalSlots { get; set; }
    public int AvailableSlots { get; set; }
    public int ReservedOrOccupiedSlots { get; set; }
    public int MaintenanceSlots { get; set; }
    public int TotalBookings { get; set; }
    public int ConfirmedBookings { get; set; }
    public int ActiveBookings { get; set; }
    public int CompletedBookings { get; set; }
    public int CancelledBookings { get; set; }
    public decimal TotalRevenue { get; set; }
    public List<Booking> RecentBookings { get; set; } = new();
    public List<LocationRevenueSummary> LocationSummaries { get; set; } = new();
}

public class LocationRevenueSummary
{
    public int LocationId { get; set; }
    public string LocationName { get; set; } = string.Empty;
    public int TotalSlots { get; set; }
    public int BookingCount { get; set; }
    public decimal Revenue { get; set; }
}

public class AdminSlotsManageViewModel
{
    public ParkingLocation Location { get; set; } = null!;
    public List<ParkingSlot> Slots { get; set; } = new();
}

public class AdminBookingsFilterViewModel
{
    public string? Search { get; set; }
    public BookingStatus? Status { get; set; }
    public int? LocationId { get; set; }
    public List<ParkingLocation> Locations { get; set; } = new();
    public List<Booking> Bookings { get; set; } = new();
}

public class AdminUserItem
{
    public string Id { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public DateTime CreatedAt { get; set; }
    public IList<string> Roles { get; set; } = new List<string>();
    public int VehicleCount { get; set; }
    public int BookingCount { get; set; }
    public bool IsLockedOut { get; set; }
}

