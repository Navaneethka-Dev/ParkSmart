using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using ParkSmart.Web.Models;

namespace ParkSmart.Web.Data;

/// <summary>
/// Entity Framework Core database context combining ASP.NET Core Identity and ParkSmart M1-M4 domain entities.
/// </summary>
public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<ParkingLocation> ParkingLocations => Set<ParkingLocation>();
    public DbSet<Level> Levels => Set<Level>();
    public DbSet<ParkingSlot> ParkingSlots => Set<ParkingSlot>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<EntryExitLog> EntryExitLogs => Set<EntryExitLog>();
    public DbSet<Payment> Payments => Set<Payment>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<ParkingLocation>(entity =>
        {
            entity.Property(e => e.PricePerHour).HasPrecision(10, 2);
            entity.HasIndex(e => e.Name);

            entity.HasOne(e => e.OperatorUser)
                .WithMany()
                .HasForeignKey(e => e.OperatorUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Level>(entity =>
        {
            entity.HasIndex(e => new { e.ParkingLocationId, e.Name }).IsUnique();

            entity.HasOne(e => e.ParkingLocation)
                .WithMany(l => l.Levels)
                .HasForeignKey(e => e.ParkingLocationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<ParkingSlot>(entity =>
        {
            entity.Property(e => e.PricePerHourOverride).HasPrecision(10, 2);
            entity.HasIndex(e => new { e.ParkingLocationId, e.SlotNumber }).IsUnique();

            entity.HasOne(e => e.ParkingLocation)
                .WithMany(l => l.Slots)
                .HasForeignKey(e => e.ParkingLocationId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Level)
                .WithMany(lv => lv.Slots)
                .HasForeignKey(e => e.LevelId)
                .OnDelete(DeleteBehavior.NoAction);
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

        builder.Entity<EntryExitLog>(entity =>
        {
            entity.HasIndex(e => e.BookingId).IsUnique();

            entity.HasOne(e => e.Booking)
                .WithOne(b => b.EntryExitLog)
                .HasForeignKey<EntryExitLog>(e => e.BookingId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.ParkingSlot)
                .WithMany()
                .HasForeignKey(e => e.ParkingSlotId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.Vehicle)
                .WithMany()
                .HasForeignKey(e => e.VehicleId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(e => e.OperatorUser)
                .WithMany()
                .HasForeignKey(e => e.OperatorUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<Payment>(entity =>
        {
            entity.Property(e => e.DurationHours).HasPrecision(8, 2);
            entity.Property(e => e.HourlyRate).HasPrecision(10, 2);
            entity.Property(e => e.Amount).HasPrecision(10, 2);

            entity.HasIndex(e => e.InvoiceNumber).IsUnique();
            entity.HasIndex(e => e.BookingId).IsUnique();

            entity.HasOne(e => e.Booking)
                .WithOne(b => b.Payment)
                .HasForeignKey<Payment>(e => e.BookingId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.User)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
