using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ParkSmart.Web.Data;
using ParkSmart.Web.Models;

namespace ParkSmart.Web.Controllers;

[Authorize]
public class VehiclesController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public VehiclesController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var userId = _userManager.GetUserId(User)!;
        var vehicles = await _db.Vehicles
            .Where(v => v.UserId == userId)
            .OrderByDescending(v => v.CreatedAt)
            .AsNoTracking()
            .ToListAsync(ct);

        return View(vehicles);
    }

    [HttpGet]
    public IActionResult Create() => View(new Vehicle());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Vehicle model, CancellationToken ct)
    {
        var userId = _userManager.GetUserId(User)!;
        ModelState.Remove(nameof(Vehicle.UserId));
        ModelState.Remove(nameof(Vehicle.User));

        var normalizedNumber = NormalizePlate(model.VehicleNumber);
        if (string.IsNullOrWhiteSpace(normalizedNumber))
        {
            ModelState.AddModelError(nameof(Vehicle.VehicleNumber), "Vehicle number is required.");
        }

        if (!ModelState.IsValid)
            return View(model);

        var duplicate = await _db.Vehicles.AnyAsync(
            v => v.UserId == userId && v.VehicleNumber == normalizedNumber, ct);
        if (duplicate)
        {
            ModelState.AddModelError(nameof(Vehicle.VehicleNumber), "This vehicle number is already registered in your account.");
            return View(model);
        }

        var vehicle = new Vehicle
        {
            UserId = userId,
            VehicleNumber = normalizedNumber,
            VehicleType = model.VehicleType,
            VehicleModel = model.VehicleModel.Trim()
        };

        _db.Vehicles.Add(vehicle);
        await _db.SaveChangesAsync(ct);
        TempData["SuccessMessage"] = $"Vehicle {vehicle.VehicleNumber} added successfully.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken ct)
    {
        var userId = _userManager.GetUserId(User)!;
        var vehicle = await _db.Vehicles.FirstOrDefaultAsync(v => v.Id == id && v.UserId == userId, ct);
        if (vehicle is null)
            return NotFound();

        return View(vehicle);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Vehicle model, CancellationToken ct)
    {
        var userId = _userManager.GetUserId(User)!;
        var vehicle = await _db.Vehicles.FirstOrDefaultAsync(v => v.Id == id && v.UserId == userId, ct);
        if (vehicle is null)
            return NotFound();

        ModelState.Remove(nameof(Vehicle.UserId));
        ModelState.Remove(nameof(Vehicle.User));

        var normalizedNumber = NormalizePlate(model.VehicleNumber);
        if (string.IsNullOrWhiteSpace(normalizedNumber))
        {
            ModelState.AddModelError(nameof(Vehicle.VehicleNumber), "Vehicle number is required.");
        }

        if (!ModelState.IsValid)
            return View(model);

        var duplicate = await _db.Vehicles.AnyAsync(
            v => v.UserId == userId && v.Id != id && v.VehicleNumber == normalizedNumber, ct);
        if (duplicate)
        {
            ModelState.AddModelError(nameof(Vehicle.VehicleNumber), "Another vehicle with this number already exists in your account.");
            return View(model);
        }

        vehicle.VehicleNumber = normalizedNumber;
        vehicle.VehicleType = model.VehicleType;
        vehicle.VehicleModel = model.VehicleModel.Trim();

        await _db.SaveChangesAsync(ct);
        TempData["SuccessMessage"] = $"Vehicle {vehicle.VehicleNumber} updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        var userId = _userManager.GetUserId(User)!;
        var vehicle = await _db.Vehicles.FirstOrDefaultAsync(v => v.Id == id && v.UserId == userId, ct);
        if (vehicle is null)
            return NotFound();

        var hasBookings = await _db.Bookings.AnyAsync(b => b.VehicleId == id && (b.Status == BookingStatus.Confirmed || b.Status == BookingStatus.Active), ct);
        if (hasBookings)
        {
            TempData["ErrorMessage"] = "Cannot delete a vehicle with active or confirmed bookings.";
            return RedirectToAction(nameof(Index));
        }

        var anyBookings = await _db.Bookings.AnyAsync(b => b.VehicleId == id, ct);
        if (anyBookings)
        {
            TempData["ErrorMessage"] = "This vehicle is linked to past booking records and cannot be removed.";
            return RedirectToAction(nameof(Index));
        }

        _db.Vehicles.Remove(vehicle);
        await _db.SaveChangesAsync(ct);
        TempData["SuccessMessage"] = $"Vehicle {vehicle.VehicleNumber} removed.";
        return RedirectToAction(nameof(Index));
    }

    private static string NormalizePlate(string? raw)
        => string.IsNullOrWhiteSpace(raw) ? string.Empty : raw.Trim().ToUpperInvariant();
}

