using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ParkSmart.Web.Models;

namespace ParkSmart.Web.Data;

/// <summary>
/// Seeds roles, initial development accounts, and realistic parking locations, slots, vehicles, and bookings.
/// </summary>
public static class DbSeeder
{
    public const string AdminRole = "Admin";
    public const string UserRole = "User";

    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration, IHostEnvironment environment)
    {
        using var scope = services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("DbSeeder");

        await context.Database.MigrateAsync();

        foreach (var roleName in new[] { AdminRole, UserRole })
        {
            if (!await roleManager.RoleExistsAsync(roleName))
            {
                await roleManager.CreateAsync(new IdentityRole(roleName));
            }
        }

        // Seed initial admin/demo users only in Development or when explicitly configured via env vars.
        var adminEmail = configuration["SeedData:AdminEmail"];
        var adminPassword = configuration["SeedData:AdminPassword"];
        var demoEmail = configuration["SeedData:DemoUserEmail"];
        var demoPassword = configuration["SeedData:DemoUserPassword"];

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
            var locations = CreateSampleLocations();
            context.ParkingLocations.AddRange(locations);
            await context.SaveChangesAsync();
            logger.LogInformation("Seeded {Count} sample parking locations and slots", locations.Count);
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

                context.Bookings.AddRange(
                    new Booking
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
                    },
                    new Booking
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
                    }
                );
                await context.SaveChangesAsync();
            }
        }
    }

    private static List<ParkingLocation> CreateSampleLocations()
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
                IsActive = true
            };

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

