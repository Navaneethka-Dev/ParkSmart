using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using ParkSmart.Web.Data;
using ParkSmart.Web.Models;
using ParkSmart.Web.Services;

namespace ParkSmart.Tests;

public class BookingServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ApplicationDbContext _db;
    private readonly FakeTimeProvider _clock;
    private readonly BookingService _service;

    public BookingServiceTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new ApplicationDbContext(options);
        _db.Database.EnsureCreated();

        _clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 3, 10, 0, 0, TimeSpan.Zero));
        _service = new BookingService(_db, _clock);
    }

    [Theory]
    [InlineData(50, 60, 1.0, 50)]
    [InlineData(50, 20, 1.0, 50)]
    [InlineData(60, 90, 1.5, 90)]
    [InlineData(40, 150, 2.5, 100)]
    public void CalculateFee_RoundsHalfHoursWithOneHourMinimum(decimal rate, int minutes, decimal expectedHours, decimal expectedAmount)
    {
        var start = _clock.GetUtcNow().UtcDateTime.AddHours(1);
        var end = start.AddMinutes(minutes);

        var (hours, amount) = _service.CalculateFee(rate, start, end);

        Assert.Equal(expectedHours, hours);
        Assert.Equal(expectedAmount, amount);
    }

    [Fact]
    public async Task CreateBooking_ValidRequest_SucceedsAndGeneratesReference()
    {
        var (user, _, slot, vehicle) = await SeedScenarioAsync();
        var start = _clock.GetUtcNow().UtcDateTime.AddHours(2);
        var end = start.AddHours(3);

        var result = await _service.CreateBookingAsync(
            new CreateBookingInput(slot.Id, vehicle.Id, start, end, "Test booking"),
            user.Id);

        Assert.True(result.Succeeded);
        Assert.NotNull(result.Booking);
        Assert.StartsWith("PK-20261203-", result.Booking!.BookingReference);
        Assert.Equal(3.0m, result.Booking.TotalHours);
        Assert.Equal(150m, result.Booking.EstimatedAmount);
        Assert.Equal(BookingStatus.Confirmed, result.Booking.Status);
    }

    [Fact]
    public async Task CreateBooking_OverlappingWindow_PreventsDoubleBooking()
    {
        var (user, _, slot, vehicle) = await SeedScenarioAsync();
        var otherUser = new ApplicationUser { Id = "u2", UserName = "u2@test.com", Email = "u2@test.com", FullName = "User Two" };
        var otherVehicle = new Vehicle { UserId = otherUser.Id, VehicleNumber = "TN 37 ZZ 9999", VehicleModel = "Swift", VehicleType = VehicleType.Hatchback };
        _db.Users.Add(otherUser);
        _db.Vehicles.Add(otherVehicle);
        await _db.SaveChangesAsync();

        var start = _clock.GetUtcNow().UtcDateTime.AddHours(2);
        var end = start.AddHours(3);

        var first = await _service.CreateBookingAsync(new CreateBookingInput(slot.Id, vehicle.Id, start, end, null), user.Id);
        Assert.True(first.Succeeded);

        // Overlapping by 1 hour
        var overlap = await _service.CreateBookingAsync(
            new CreateBookingInput(slot.Id, otherVehicle.Id, start.AddHours(2), end.AddHours(2), null),
            otherUser.Id);

        Assert.False(overlap.Succeeded);
        Assert.Contains("already reserved", overlap.ErrorMessage, StringComparison.OrdinalIgnoreCase);

        // Adjacent non-overlapping window should succeed
        var adjacent = await _service.CreateBookingAsync(
            new CreateBookingInput(slot.Id, otherVehicle.Id, end, end.AddHours(2), null),
            otherUser.Id);

        Assert.True(adjacent.Succeeded);
    }

    [Fact]
    public async Task CreateBooking_PastDateOrMaintenanceSlot_IsRejected()
    {
        var (user, loc, _, vehicle) = await SeedScenarioAsync();
        var maintSlot = new ParkingSlot
        {
            ParkingLocationId = loc.Id,
            SlotNumber = "A-99",
            FloorOrZone = "Level 1",
            SlotType = SlotType.Standard,
            Status = SlotStatus.Maintenance
        };
        _db.ParkingSlots.Add(maintSlot);
        await _db.SaveChangesAsync();

        var now = _clock.GetUtcNow().UtcDateTime;

        var pastResult = await _service.CreateBookingAsync(
            new CreateBookingInput(maintSlot.Id, vehicle.Id, now.AddHours(-2), now.AddHours(-1), null),
            user.Id);
        Assert.False(pastResult.Succeeded);

        var maintResult = await _service.CreateBookingAsync(
            new CreateBookingInput(maintSlot.Id, vehicle.Id, now.AddHours(1), now.AddHours(3), null),
            user.Id);
        Assert.False(maintResult.Succeeded);
        Assert.Contains("maintenance", maintResult.ErrorMessage, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CancelBooking_OwnerCancels_FreesSlotForSubsequentBooking()
    {
        var (user, _, slot, vehicle) = await SeedScenarioAsync();
        var start = _clock.GetUtcNow().UtcDateTime.AddHours(1);
        var end = start.AddHours(2);

        var created = await _service.CreateBookingAsync(new CreateBookingInput(slot.Id, vehicle.Id, start, end, null), user.Id);
        Assert.True(created.Succeeded);

        // Unauthorized user cannot cancel
        var unauthorizedCancel = await _service.CancelBookingAsync(created.Booking!.Id, "someone-else", isAdmin: false);
        Assert.False(unauthorizedCancel.Succeeded);

        // Owner cancels
        var ownerCancel = await _service.CancelBookingAsync(created.Booking.Id, user.Id, isAdmin: false);
        Assert.True(ownerCancel.Succeeded);
        Assert.Equal(BookingStatus.Cancelled, ownerCancel.Booking!.Status);

        // Slot is now free for the same window
        var rebooked = await _service.CreateBookingAsync(new CreateBookingInput(slot.Id, vehicle.Id, start, end, null), user.Id);
        Assert.True(rebooked.Succeeded);
    }

    private async Task<(ApplicationUser, ParkingLocation, ParkingSlot, Vehicle)> SeedScenarioAsync()
    {
        var user = new ApplicationUser { Id = "u1", UserName = "u1@test.com", Email = "u1@test.com", FullName = "User One" };
        var location = new ParkingLocation
        {
            Name = "Test Hub",
            Address = "123 Main Rd",
            Description = "Desc",
            PricePerHour = 50m,
            TotalSlots = 5,
            IsActive = true
        };
        _db.Users.Add(user);
        _db.ParkingLocations.Add(location);
        await _db.SaveChangesAsync();

        var slot = new ParkingSlot
        {
            ParkingLocationId = location.Id,
            SlotNumber = "A-01",
            FloorOrZone = "Level 1",
            SlotType = SlotType.Standard,
            Status = SlotStatus.Available
        };
        var vehicle = new Vehicle
        {
            UserId = user.Id,
            VehicleNumber = "TN 37 AB 1234",
            VehicleModel = "Honda City",
            VehicleType = VehicleType.Sedan
        };
        _db.ParkingSlots.Add(slot);
        _db.Vehicles.Add(vehicle);
        await _db.SaveChangesAsync();

        return (user, location, slot, vehicle);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private sealed class FakeTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _utcNow;
        public FakeTimeProvider(DateTimeOffset utcNow) => _utcNow = utcNow;
        public override DateTimeOffset GetUtcNow() => _utcNow;
    }
}

