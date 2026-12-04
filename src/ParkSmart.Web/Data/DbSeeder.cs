using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ParkSmart.Web.Models;

namespace ParkSmart.Web.Data;

/// <summary>
/// Seeds roles (Admin, LotOperator, User), initial development accounts, lots, levels, slots, logs, and payments.
/// </summary>
public static class DbSeeder
{
    public const string AdminRole = "Admin";
    public const string OperatorRole = "LotOperator";
    public const string UserRole = "User";

    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration, IHostEnvironment environment)
    {
        using var scope = services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

        await context.Database.MigrateAsync();

        foreach (var roleName in new[] { AdminRole, OperatorRole, UserRole })
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                await roleManager.CreateAsync(new IdentityRole(roleName));
            }
        }

        var adminEmail = configuration["SeedData:AdminEmail"];
        var adminPassword = configuration["SeedData:AdminPassword"];
        var operatorEmail = configuration["SeedData:OperatorEmail"];
        var operatorPassword = configuration["SeedData:OperatorPassword"];
        var demoEmail = configuration["SeedData:DemoUserEmail"];
        var demoPassword = configuration["SeedData:DemoUserPassword"];

        ApplicationUser? operatorUser = null;
        ApplicationUser? demoUser = null;

        if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
        {
            var admin = await userManager.FindByEmailAsync(adminEmail);
            if (admin is null)
            {
                admin = new ApplicationUser
                {
                    UserName = adminEmail,
                    Email = adminEmail,
                    FullName = "ParkSmart Administrator",
                    EmailConfirmed = true,
                    PhoneNumber = "+91 98765 00001"
                };
                var result = await userManager.CreateAsync(admin, adminPassword);
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(admin, AdminRole);
                    logger.LogInformation("Seeded administrator account {Email}", adminEmail);
                }
            }
            else if (!await userManager.IsInRoleAsync(admin, AdminRole))
            {
                await userManager.AddToRoleAsync(admin, AdminRole);
            }
        }

        if (environment.IsDevelopment() && !string.IsNullOrWhiteSpace(operatorEmail) && !string.IsNullOrWhiteSpace(operatorPassword))
        {
            operatorUser = await userManager.FindByEmailAsync(operatorEmail);
            if (operatorUser is null)
            {
                operatorUser = new ApplicationUser
                {
                    UserName = operatorEmail,
                    Email = operatorEmail,
                    FullName = "Arjun Kumar (Lot Operator)",
                    EmailConfirmed = true,
                    PhoneNumber = "+91 98765 11111"
                };
                var result = await userManager.CreateAsync(operatorUser, operatorPassword);
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(operatorUser, OperatorRole);
                    logger.LogInformation("Seeded lot operator account {Email}", operatorEmail);
                }
            }
            else if (!await userManager.IsInRoleAsync(operatorUser, OperatorRole))
            {
                await userManager.AddToRoleAsync(operatorUser, OperatorRole);
            }
        }

        if (environment.IsDevelopment() && !string.IsNullOrWhiteSpace(demoEmail) && !string.IsNullOrWhiteSpace(demoPassword))
        {
            demoUser = await userManager.FindByEmailAsync(demoEmail);
            if (demoUser is null)
            {
                demoUser = new ApplicationUser
                {
                    UserName = demoEmail,
                    Email = demoEmail,
                    FullName = "K. A. Navaneethraj",
                    EmailConfirmed = true,
                    PhoneNumber = "+91 98765 43210"
                };
                var result = await userManager.CreateAsync(demoUser, demoPassword);
                if (result.Succeeded)
                {
                    await userManager.AddToRoleAsync(demoUser, UserRole);
                    logger.LogInformation("Seeded demo user account {Email}", demoEmail);
                }
            }
        }

        if (!await context.ParkingLocations.AnyAsync())
        {
            var locations = CreateSampleLocations(operatorUser?.Id);
            context.ParkingLocations.AddRange(locations);
            await context.SaveChangesAsync();

            // Backfill LevelId on slots now that Level IDs are generated
            foreach (var loc in locations)
            {
                var level1 = loc.Levels.FirstOrDefault(l => l.DisplayOrder == 1);
                var level2 = loc.Levels.FirstOrDefault(l => l.DisplayOrder == 2);
                foreach (var slot in loc.Slots)
                {
                    slot.LevelId = slot.FloorOrZone.Contains("Level 1") ? level1?.Id : level2?.Id;
                }
            }
            await context.SaveChangesAsync();
            logger.LogInformation("Seeded {Count} sample parking locations, levels, and slots", locations.Count);
        }

        if (environment.IsDevelopment() && demoUser is not null && !await context.Vehicles.AnyAsync(v => v.UserId == demoUser.Id))
        {
            var v1 = new Vehicle
            {
                UserId = demoUser.Id,
                VehicleNumber = "TN 37 CS 4021",
                VehicleType = VehicleType.Sedan,
                VehicleModel = "Honda City ZX"
            };
            var v2 = new Vehicle
            {
                UserId = demoUser.Id,
                VehicleNumber = "TN 38 EV 9088",
                VehicleType = VehicleType.EV,
                VehicleModel = "Tata Nexon EV"
            };
            context.Vehicles.AddRange(v1, v2);
            await context.SaveChangesAsync();

            var firstSlot = await context.ParkingSlots.Include(s => s.ParkingLocation).OrderBy(s => s.Id).FirstOrDefaultAsync(s => s.Status == SlotStatus.Available);
            var secondSlot = await context.ParkingSlots.Include(s => s.ParkingLocation).OrderBy(s => s.Id).Skip(1).FirstOrDefaultAsync(s => s.Status == SlotStatus.Available);

            if (firstSlot is not null && secondSlot is not null)
            {
                var now = DateTime.UtcNow;
                var rate1 = firstSlot.EffectiveHourlyRate;
                var rate2 = secondSlot.EffectiveHourlyRate;

                var completedBooking = new Booking
                {
                    BookingReference = "PK-20261201-DEMO01",
                    UserId = demoUser.Id,
                    ParkingSlotId = firstSlot.Id,
                    VehicleId = v1.Id,
                    StartTime = now.AddDays(-2),
                    EndTime = now.AddDays(-2).AddHours(3),
                    TotalHours = 3m,
                    HourlyRate = rate1,
                    EstimatedAmount = rate1 * 3m,
                    Status = BookingStatus.Completed,
                    Notes = "Campus event visit"
                };

                var upcomingBooking = new Booking
                {
                    BookingReference = "PK-20261203-DEMO02",
                    UserId = demoUser.Id,
                    ParkingSlotId = secondSlot.Id,
                    VehicleId = v2.Id,
                    StartTime = now.AddHours(4),
                    EndTime = now.AddHours(7),
                    TotalHours = 3m,
                    HourlyRate = rate2,
                    EstimatedAmount = rate2 * 3m,
                    Status = BookingStatus.Confirmed,
                    Notes = "Evening shopping reservation"
                };

                context.Bookings.AddRange(completedBooking, upcomingBooking);
                await context.SaveChangesAsync();

                context.EntryExitLogs.Add(new EntryExitLog
                {
                    BookingId = completedBooking.Id,
                    ParkingSlotId = firstSlot.Id,
                    VehicleId = v1.Id,
                    OperatorUserId = operatorUser?.Id,
                    EntryTimeUtc = completedBooking.StartTime,
                    ExitTimeUtc = completedBooking.EndTime,
                    GateCode = "GATE-A1",
                    Status = EntryExitStatus.CheckedOut,
                    Remarks = "Smooth automated exit"
                });

                context.Payments.Add(new Payment
                {
                    InvoiceNumber = "INV-20261201-DEMO01",
                    BookingId = completedBooking.Id,
                    UserId = demoUser.Id,
                    DurationHours = 3m,
                    HourlyRate = rate1,
                    Amount = rate1 * 3m,
                    IsMonthlyPassApplied = false,
                    PaymentMethod = PaymentMethod.UPI,
                    Status = PaymentStatus.Paid,
                    CalculationSource = "BillingService",
                    GeneratedAtUtc = completedBooking.EndTime,
                    PaidAtUtc = completedBooking.EndTime.AddMinutes(2)
                });

                await context.SaveChangesAsync();
            }
        }
    }

    private static List<ParkingLocation> CreateSampleLocations(string? operatorUserId)
    {
        var specs = new[]
        {
            new
            {
                Name = "SKCT Central Smart Hub",
                Address = "Kovaipudur Main Road, Coimbatore 641042",
                Description = "Multi-level covered campus and visitor smart parking hub with automated ANPR gates, EV fast-charging bays, and 24/7 CCTV surveillance.",
                Type = ParkingType.MultiLevel,
                Hours = "05:30 AM - 11:30 PM",
                Price = 40m,
                Facilities = "CCTV, 24/7 Security, EV Chargers, Covered Roof, Digital Gate",
                Keywords = "SKCT, College, Campus, Kovaipudur, Kuniyamuthur, IT",
                Lat = 10.9381,
                Lon = 76.9355,
                Prefix = "A",
                Count = 16
            },
            new
            {
                Name = "Brookefields City Plaza Garage",
                Address = "67-71 Dr Krishnasamy Mudaliyar Rd, Coimbatore 641001",
                Description = "High-capacity covered mall & business district parking with wide SUV bays, express exit lanes, and wheelchair-accessible elevators.",
                Type = ParkingType.Covered,
                Hours = "24/7",
                Price = 60m,
                Facilities = "CCTV, Elevator Access, Wheelchair Access, Covered Roof, Card & UPI",
                Keywords = "Brookefields, Mall, Shopping, RS Puram, City Center, Cinema",
                Lat = 11.0086,
                Lon = 76.9597,
                Prefix = "B",
                Count = 16
            },
            new
            {
                Name = "Coimbatore Junction Express Lot",
                Address = "Station Road, Gopalapuram, Coimbatore 641018",
                Description = "Convenient open-air and shaded commuter parking steps away from Railway Station Platform 1 with short-term and overnight booking support.",
                Type = ParkingType.OpenAir,
                Hours = "24/7",
                Price = 35m,
                Facilities = "24/7 Security, Night Lighting, Overnight Allowed, CCTV",
                Keywords = "Railway Station, Junction, Train, Gopalapuram, Town Hall, Gandhipuram",
                Lat = 10.9974,
                Lon = 76.9669,
                Prefix = "C",
                Count = 12
            },
            new
            {
                Name = "TIDEL Park EV & Tech Deck",
                Address = "ELCOT SEZ, Avinashi Road, Peelamedu, Coimbatore 641014",
                Description = "Dedicated tech corridor parking deck featuring 60kW DC EV charging slots, shaded commuter bays, and seamless pre-reserved office entry.",
                Type = ParkingType.EVHub,
                Hours = "06:00 AM - 11:00 PM",
                Price = 50m,
                Facilities = "EV Fast Charging, Covered Roof, CCTV, 24/7 Security, Restrooms",
                Keywords = "TIDEL Park, IT Park, Peelamedu, ELCOT, Hopes, Tech",
                Lat = 11.0322,
                Lon = 77.0188,
                Prefix = "E",
                Count = 12
            },
            new
            {
                Name = "Coimbatore Airport Valet Terminal",
                Address = "Civil Aerodrome Post, Avinashi Road, Coimbatore 641014",
                Description = "Premium airport departure/arrival valet and self-park facility with luggage assistance, covered bays, and flight-delay flexible extensions.",
                Type = ParkingType.Valet,
                Hours = "24/7",
                Price = 80m,
                Facilities = "Valet Service, Covered Roof, 24/7 Security, EV Chargers, Luggage Assist",
                Keywords = "Airport, Flight, Terminal, Peelamedu, Avinashi Road, Valet",
                Lat = 11.0300,
                Lon = 77.0434,
                Prefix = "V",
                Count = 12
            }
        };

        var result = new List<ParkingLocation>();
        foreach (var spec in specs)
        {
            var loc = new ParkingLocation
            {
                Name = spec.Name,
                Address = spec.Address,
                Description = spec.Description,
                ParkingType = spec.Type,
                OperatingHours = spec.Hours,
                TotalSlots = spec.Count,
                PricePerHour = spec.Price,
                Facilities = spec.Facilities,
                AreaKeywords = spec.Keywords,
                Latitude = spec.Lat,
                Longitude = spec.Lon,
                OperatorUserId = operatorUserId,
                IsActive = true
            };

            loc.Levels.Add(new Level
            {
                Name = "Level 1 - Zone A",
                ZoneCode = "L1-A",
                DisplayOrder = 1,
                Description = "Ground / Entry Deck with Accessible & EV Priority Bays"
            });
            loc.Levels.Add(new Level
            {
                Name = "Level 2 - Zone B",
                ZoneCode = "L2-B",
                DisplayOrder = 2,
                Description = "Upper Deck Standard & Long-Stay Bays"
            });

            for (int i = 1; i <= spec.Count; i++)
            {
                var zone = i <= spec.Count / 2 ? "Level 1 - Zone A" : "Level 2 - Zone B";
                var slotType = i switch
                {
                    1 or 2 => SlotType.Accessible,
                    3 or 4 => SlotType.EVCharging,
                    5 or 6 => SlotType.LargeSUV,
                    7 or 8 => SlotType.Compact,
                    _ => SlotType.Standard
                };

                var status = i switch
                {
                    var n when n == spec.Count => SlotStatus.Maintenance,
                    var n when n == spec.Count - 1 => SlotStatus.Occupied,
                    _ => SlotStatus.Available
                };

                loc.Slots.Add(new ParkingSlot
                {
                    SlotNumber = $"{spec.Prefix}-{i:D2}",
                    FloorOrZone = zone,
                    SlotType = slotType,
                    Status = status,
                    Notes = status == SlotStatus.Maintenance ? "Sensor calibration scheduled" : null
                });
            }

            result.Add(loc);
        }

        return result;
    }
}
