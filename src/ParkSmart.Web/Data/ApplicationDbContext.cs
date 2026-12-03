using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ParkSmart.Web.Models;

namespace ParkSmart.Web.Data;

/// <summary>
/// Entity Framework Core database context combining ASP.NET Core Identity and ParkSmart domain entities.
/// </summary>
public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<ParkingLocation> ParkingLocations => Set<ParkingLocation>();
    public DbSet<ParkingSlot> ParkingSlots => Set<ParkingSlot>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Booking> Bookings => Set<Booking>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ParkingLocation>(entity =>
        {
            entity.Property(e => e.PricePerHour).HasPrecision(10, 2);
            entity.HasIndex(e => e.Name);
        });

        builder.Entity<ParkingSlot>(entity =>
        {
            entity.Property(e => e.PricePerHourOverride).HasPrecision(10, 2);
            entity.HasIndex(e => new { e.ParkingLocationId, e.SlotNumber }).IsUnique();

            entity.HasOne(e => e.ParkingLocation)
                .WithMany(l => l.Slots)
                .HasForeignKey(e => e.ParkingLocationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Vehicle>(entity =>
        {
            entity.HasIndex(e => new { e.UserId, e.VehicleNumber }).IsUnique();

            entity.HasOne(e => e.User)
                .WithMany(u => u.Vehicles)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Booking>(entity =>
        {
            entity.Property(e => e.TotalHours).HasPrecision(8, 2);
            entity.Property(e => e.HourlyRate).HasPrecision(10, 2);
            entity.Property(e => e.EstimatedAmount).HasPrecision(10, 2);

            entity.HasIndex(e => e.BookingReference).IsUnique();
            entity.HasIndex(e => new { e.ParkingSlotId, e.Status, e.StartTime, e.EndTime });

            entity.HasOne(e => e.User)
                .WithMany(u => u.Bookings)
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.ParkingSlot)
                .WithMany(s => s.Bookings)
                .HasForeignKey(e => e.ParkingSlotId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Vehicle)
                .WithMany(v => v.Bookings)
                .HasForeignKey(e => e.VehicleId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}

