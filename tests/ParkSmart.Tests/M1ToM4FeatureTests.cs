using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using ParkSmart.Web.Data;
using ParkSmart.Web.Events;
using ParkSmart.Web.Models;
using ParkSmart.Web.Services;

namespace ParkSmart.Tests;

public class M1ToM4FeatureTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly ApplicationDbContext _db;
    private readonly FakeTimeProvider _clock;
    private readonly IDistributedCache _cache;
    private readonly LotService _lotService;
    private readonly StubFeatureManager _featureManager;
    private readonly BillingService _billingService;
    private readonly BookingService _bookingService;
    private readonly EntryExitService _entryExitService;
    private readonly AgentBookingService _agentService;

    public M1ToM4FeatureTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlite(_connection)
            .Options;

        _db = new ApplicationDbContext(options);
        _db.Database.EnsureCreated();

        _clock = new FakeTimeProvider(new DateTimeOffset(2026, 12, 4, 8, 0, 0, TimeSpan.Zero));
        _cache = new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions()));
        _lotService = new LotService(_db, _cache, NullLogger<LotService>.Instance);
        _featureManager = new StubFeatureManager(monthlyPassesEnabled: true);
        _billingService = new BillingService(_db, _featureManager, _clock, NullLogger<BillingService>.Instance);
        _bookingService = new BookingService(_db, _clock, _lotService, _featureManager);
        var publisher = new VehicleEventPublisher([_billingService]);
        _entryExitService = new EntryExitService(_db, publisher, _lotService, _clock);
        _agentService = new AgentBookingService(_db, _lotService, _bookingService);
    }

    [Fact]
    public async Task LotService_CachesFreeSlotCountAndInvalidatesOnChange()
    {
        var (_, airportLot, _, _) = await SeedMultiLotScenarioAsync();

        var firstRead = await _lotService.GetFreeSlotCountAsync(airportLot.Id);
        Assert.False(firstRead.FromCache);
        Assert.Equal(1, firstRead.FreeSlots);

        var secondRead = await _lotService.GetFreeSlotCountAsync(airportLot.Id);
        Assert.True(secondRead.FromCache);
        Assert.Equal(1, secondRead.FreeSlots);

        await _lotService.InvalidateFreeSlotCacheAsync(airportLot.Id);
        var afterInvalidate = await _lotService.GetFreeSlotCountAsync(airportLot.Id);
        Assert.False(afterInvalidate.FromCache);
    }

    [Fact]
    public async Task EntryExit_CheckInAndCheckOut_RaisesVehicleExitedEventAndGeneratesBill()
    {
        var (driver, airportLot, slot, vehicle) = await SeedMultiLotScenarioAsync();
        var start = _clock.GetUtcNow().UtcDateTime.AddMinutes(30);
        var end = start.AddHours(2);

        var booked = await _bookingService.CreateBookingAsync(
            new CreateBookingInput(slot.Id, vehicle.Id, start, end, null),
            driver.Id);
        Assert.True(booked.Succeeded);

        var checkIn = await _entryExitService.CheckInAsync(booked.Booking!.Id, "op-1", "GATE-A1");
        Assert.True(checkIn.Succeeded);
        Assert.Equal(SlotStatus.Occupied, (await _db.ParkingSlots.FindAsync(slot.Id))!.Status);

        _clock.Advance(TimeSpan.FromHours(2));
        var checkOut = await _entryExitService.CheckOutAsync(booked.Booking.Id, "op-1");

        Assert.True(checkOut.Succeeded);
        Assert.NotNull(checkOut.GeneratedPayment);
        Assert.Equal(2.0m, checkOut.GeneratedPayment!.DurationHours);
        Assert.Equal(160m, checkOut.GeneratedPayment.Amount);
        Assert.Equal(PaymentStatus.Pending, checkOut.GeneratedPayment.Status);
        Assert.Equal(SlotStatus.Available, (await _db.ParkingSlots.FindAsync(slot.Id))!.Status);
        Assert.Equal(BookingStatus.Completed, (await _db.Bookings.FindAsync(booked.Booking.Id))!.Status);
    }

    [Fact]
    public async Task MonthlyPassFlag_WaivesFeeWhenEnabled()
    {
        var (driver, _, slot, vehicle) = await SeedMultiLotScenarioAsync();
        var start = _clock.GetUtcNow().UtcDateTime.AddHours(1);
        var end = start.AddHours(3);

        var booked = await _bookingService.CreateBookingAsync(
            new CreateBookingInput(slot.Id, vehicle.Id, start, end, null, IsMonthlyPass: true),
            driver.Id);

        Assert.True(booked.Succeeded);
        Assert.True(booked.Booking!.IsMonthlyPass);
        Assert.Equal(0m, booked.Booking.EstimatedAmount);

        await _entryExitService.CheckInAsync(booked.Booking.Id, "op-1");
        _clock.Advance(TimeSpan.FromHours(3));
        var exited = await _entryExitService.CheckOutAsync(booked.Booking.Id, "op-1");

        Assert.True(exited.Succeeded);
        Assert.NotNull(exited.GeneratedPayment);
        Assert.True(exited.GeneratedPayment!.IsMonthlyPassApplied);
        Assert.Equal(0m, exited.GeneratedPayment.Amount);
        Assert.Equal(PaymentStatus.Waived, exited.GeneratedPayment.Status);
    }

    [Fact]
    public async Task AgentBookingService_FindsNearestLotForDestinationAndBooksSlot()
    {
        var (driver, airportLot, airportSlot, vehicle) = await SeedMultiLotScenarioAsync();
        var start = _clock.GetUtcNow().UtcDateTime.AddHours(2);
        var end = start.AddHours(4);

        var result = await _agentService.FindAndBookAsync(
            new AgentBookingRequest("Coimbatore Airport", start, end, vehicle.Id, SlotType.EVCharging, false, AutoBook: true),
            driver.Id);

        Assert.True(result.Succeeded);
        Assert.NotNull(result.SelectedCandidate);
        Assert.Equal(airportLot.Id, result.SelectedCandidate!.LocationId);
        Assert.Equal(airportSlot.Id, result.SelectedCandidate.SlotId);
        Assert.NotNull(result.ConfirmedBooking);
        Assert.StartsWith("PK-", result.ConfirmedBooking!.BookingReference);
    }

    private async Task<(ApplicationUser Driver, ParkingLocation AirportLot, ParkingSlot AirportSlot, Vehicle Vehicle)> SeedMultiLotScenarioAsync()
    {
        var driver = new ApplicationUser { Id = "drv-1", UserName = "drv@test.com", Email = "drv@test.com", FullName = "Driver" };
        var op = new ApplicationUser { Id = "op-1", UserName = "op@test.com", Email = "op@test.com", FullName = "Operator" };

        var skctLot = new ParkingLocation
        {
            Name = "SKCT Hub",
            Address = "Kovaipudur",
            Description = "Campus",
            PricePerHour = 40m,
            TotalSlots = 1,
            AreaKeywords = "SKCT, College, Kovaipudur",
            Latitude = 10.9381,
            Longitude = 76.9355,
            IsActive = true
        };
        var airportLot = new ParkingLocation
        {
            Name = "Coimbatore Airport Terminal",
            Address = "Avinashi Road",
            Description = "Airport",
            PricePerHour = 80m,
            TotalSlots = 1,
            AreaKeywords = "Airport, Flight, Peelamedu",
            Latitude = 11.0300,
            Longitude = 77.0434,
            IsActive = true
        };

        _db.Users.AddRange(driver, op);
        _db.ParkingLocations.AddRange(skctLot, airportLot);
        await _db.SaveChangesAsync();

        var skctLevel = new Level { ParkingLocationId = skctLot.Id, Name = "Level 1", ZoneCode = "L1", DisplayOrder = 1 };
        var airportLevel = new Level { ParkingLocationId = airportLot.Id, Name = "Level 1", ZoneCode = "L1", DisplayOrder = 1 };
        _db.Levels.AddRange(skctLevel, airportLevel);
        await _db.SaveChangesAsync();

        var skctSlot = new ParkingSlot { ParkingLocationId = skctLot.Id, LevelId = skctLevel.Id, SlotNumber = "A-01", FloorOrZone = "Level 1", SlotType = SlotType.Standard, Status = SlotStatus.Available };
        var airportSlot = new ParkingSlot { ParkingLocationId = airportLot.Id, LevelId = airportLevel.Id, SlotNumber = "V-01", FloorOrZone = "Level 1", SlotType = SlotType.EVCharging, Status = SlotStatus.Available };
        var vehicle = new Vehicle { UserId = driver.Id, VehicleNumber = "TN 37 M4 0001", VehicleModel = "Nexon EV", VehicleType = VehicleType.EV };

        _db.ParkingSlots.AddRange(skctSlot, airportSlot);
        _db.Vehicles.Add(vehicle);
        await _db.SaveChangesAsync();

        return (driver, airportLot, airportSlot, vehicle);
    }

    public void Dispose()
    {
        _db.Dispose();
        _connection.Dispose();
    }

    private sealed class FakeTimeProvider : TimeProvider
    {
        private DateTimeOffset _utcNow;
        public FakeTimeProvider(DateTimeOffset utcNow) => _utcNow = utcNow;
        public override DateTimeOffset GetUtcNow() => _utcNow;
        public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);
    }

    private sealed class StubFeatureManager : IFeatureManager
    {
        private readonly bool _monthlyPassesEnabled;
        public StubFeatureManager(bool monthlyPassesEnabled) => _monthlyPassesEnabled = monthlyPassesEnabled;

        public async IAsyncEnumerable<string> GetFeatureNamesAsync()
        {
            yield return "MonthlyPasses";
            await Task.CompletedTask;
        }

        public Task<bool> IsEnabledAsync(string feature)
            => Task.FromResult(feature == "MonthlyPasses" && _monthlyPassesEnabled);

        public Task<bool> IsEnabledAsync<TContext>(string feature, TContext context)
            => IsEnabledAsync(feature);
    }
}
