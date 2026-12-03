namespace ParkSmart.Web.Models;

public enum ParkingType
{
    MultiLevel = 0,
    Covered = 1,
    OpenAir = 2,
    EVHub = 3,
    Valet = 4
}

public enum SlotType
{
    Standard = 0,
    Compact = 1,
    LargeSUV = 2,
    EVCharging = 3,
    Accessible = 4
}

public enum SlotStatus
{
    Available = 0,
    Occupied = 1,
    Maintenance = 2
}

public enum VehicleType
{
    Hatchback = 0,
    Sedan = 1,
    SUV = 2,
    EV = 3,
    TwoWheeler = 4
}

public enum BookingStatus
{
    Confirmed = 0,
    Active = 1,
    Completed = 2,
    Cancelled = 3
}

