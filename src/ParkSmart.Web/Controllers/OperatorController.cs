using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ParkSmart.Web.Data;
using ParkSmart.Web.Models;
using ParkSmart.Web.Services;
using ParkSmart.Web.ViewModels;

namespace ParkSmart.Web.Controllers;

[Authorize(Roles = $"{DbSeeder.OperatorRole},{DbSeeder.AdminRole}")]
public class OperatorController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IEntryExitService _entryExitService;
    private readonly IBillingService _billingService;

    public OperatorController(
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager,
        IEntryExitService entryExitService,
        IBillingService billingService)
    {
        _db = db;
        _userManager = userManager;
        _entryExitService = entryExitService;
        _billingService = billingService;
    }

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user is null)
            return Challenge();

        var isAdmin = User.IsInRole(DbSeeder.AdminRole);

        var assignedLots = await _db.ParkingLocations
            .Include(l => l.Slots)
            .Include(l => l.Levels)
            .Where(l => isAdmin || l.OperatorUserId == user.Id || l.OperatorUserId == null)
            .AsNoTracking()
            .ToListAsync(ct);

        var lotIds = assignedLots.Select(l => l.Id).ToHashSet();

        var bookings = await _db.Bookings
            .Include(b => b.User)
            .Include(b => b.Vehicle)
            .Include(b => b.EntryExitLog)
            .Include(b => b.Payment)
            .Include(b => b.ParkingSlot!)
                .ThenInclude(s => s.ParkingLocation)
            .Where(b => lotIds.Contains(b.ParkingSlot!.ParkingLocationId))
            .OrderByDescending(b => b.CreatedAt)
            .AsNoTracking()
            .ToListAsync(ct);

        var recentLogs = await _db.EntryExitLogs
            .Include(l => l.Booking)
            .Include(l => l.Vehicle)
            .Include(l => l.ParkingSlot!)
                .ThenInclude(s => s.ParkingLocation)
            .Where(l => lotIds.Contains(l.ParkingSlot!.ParkingLocationId))
            .OrderByDescending(l => l.EntryTimeUtc)
            .Take(20)
            .AsNoTracking()
            .ToListAsync(ct);

        var recentPayments = await _db.Payments
            .Include(p => p.Booking!)
                .ThenInclude(b => b.ParkingSlot!)
                    .ThenInclude(s => s.ParkingLocation)
            .Include(p => p.User)
            .Where(p => lotIds.Contains(p.Booking!.ParkingSlot!.ParkingLocationId))
            .OrderByDescending(p => p.GeneratedAtUtc)
            .Take(20)
            .AsNoTracking()
            .ToListAsync(ct);

        var model = new OperatorDashboardViewModel
        {
            OperatorName = user.FullName,
            AssignedLots = assignedLots,
            ConfirmedQueue = bookings.Where(b => b.Status == BookingStatus.Confirmed).ToList(),
            ActiveParked = bookings.Where(b => b.Status == BookingStatus.Active).ToList(),
            RecentLogs = recentLogs,
            RecentPayments = recentPayments,
            TotalCollectedRevenue = recentPayments.Where(p => p.Status == PaymentStatus.Paid).Sum(p => p.Amount),
            PendingBillsCount = recentPayments.Count(p => p.Status == PaymentStatus.Pending)
        };

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckIn(int bookingId, string gateCode = "GATE-1", string? remarks = null, CancellationToken ct = default)
    {
        var operatorId = _userManager.GetUserId(User)!;
        var result = await _entryExitService.CheckInAsync(bookingId, operatorId, gateCode, remarks, ct);

        if (result.Succeeded)
            TempData["SuccessMessage"] = $"Vehicle checked in at {result.Log?.GateCode}. Booking is now Active.";
        else
            TempData["ErrorMessage"] = result.ErrorMessage ?? "Check-in failed.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CheckOut(int bookingId, string? remarks = null, CancellationToken ct = default)
    {
        var operatorId = _userManager.GetUserId(User)!;
        var result = await _entryExitService.CheckOutAsync(bookingId, operatorId, remarks, ct);

        if (result.Succeeded)
        {
            var inv = result.GeneratedPayment;
            TempData["SuccessMessage"] = inv is not null
                ? $"VehicleExited event processed! Generated invoice {inv.InvoiceNumber} for ₹{inv.Amount:0.00} ({inv.CalculationSource})."
                : "Vehicle checked out successfully.";
        }
        else
        {
            TempData["ErrorMessage"] = result.ErrorMessage ?? "Check-out failed.";
        }

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkPaid(int paymentId, PaymentMethod paymentMethod = PaymentMethod.UPI, CancellationToken ct = default)
    {
        var payment = await _billingService.MarkPaidAsync(paymentId, paymentMethod, ct);
        if (payment is null)
            TempData["ErrorMessage"] = "Invoice not found.";
        else
            TempData["SuccessMessage"] = $"Invoice {payment.InvoiceNumber} marked as Paid via {payment.PaymentMethod}.";

        return RedirectToAction(nameof(Index));
    }
}
