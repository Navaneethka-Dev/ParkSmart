using ParkSmart.Web.Models;

namespace ParkSmart.Web.ViewModels;

public class HomeViewModel
{
    public int TotalLocations { get; set; }
    public int TotalSlots { get; set; }
    public int AvailableSlots { get; set; }
    public int TotalBookings { get; set; }
    public List<LocationCardItem> FeaturedLocations { get; set; } = new();
}

public class LocationCardItem
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ParkingType ParkingType { get; set; }
    public string OperatingHours { get; set; } = string.Empty;
    public decimal PricePerHour { get; set; }
    public string Facilities { get; set; } = string.Empty;
    public int TotalSlots { get; set; }
    public int AvailableSlots { get; set; }
    public int MaintenanceSlots { get; set; }
}

public class LocationListViewModel
{
    public string? SearchQuery { get; set; }
    public ParkingType? ParkingType { get; set; }
    public decimal? MaxPrice { get; set; }
    public List<LocationCardItem> Locations { get; set; } = new();
}

public class SlotGridItem
{
    public int Id { get; set; }
    public string SlotNumber { get; set; } = string.Empty;
    public string FloorOrZone { get; set; } = string.Empty;
    public SlotType SlotType { get; set; }
    public SlotStatus BaseStatus { get; set; }
    public bool IsReservedForWindow { get; set; }
    public decimal EffectivePrice { get; set; }
    public string? Notes { get; set; }

    public string VisualState => BaseStatus == SlotStatus.Maintenance
        ? "Maintenance"
        : (BaseStatus == SlotStatus.Occupied || IsReservedForWindow) ? "Reserved" : "Available";
}

public class LocationDetailsViewModel
{
    public ParkingLocation Location { get; set; } = null!;
    public DateTime FilterStartLocal { get; set; }
    public DateTime FilterEndLocal { get; set; }
    public int AvailableCount { get; set; }
    public int ReservedCount { get; set; }
    public int MaintenanceCount { get; set; }
    public Dictionary<string, List<SlotGridItem>> SlotsByZone { get; set; } = new();
}

