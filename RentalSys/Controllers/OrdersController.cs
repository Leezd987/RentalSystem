using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RentalSys.Data;
using RentalSys.Models.Entities;
using RentalSys.Services;

namespace RentalSys.Controllers
{
    [Authorize]
    public class OrdersController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ICurrentUserService _currentUser;
        private readonly IOrderService _orderService;
        private readonly IConfiguration _configuration;
        private readonly IReceiptPdfService _receiptPdfService;
        private readonly ICartService _cartService;
        private readonly IAuditService _auditService;

        public OrdersController(
            ApplicationDbContext context,
            ICurrentUserService currentUser,
            IOrderService orderService,
            IConfiguration configuration,
            IReceiptPdfService receiptPdfService,
            ICartService cartService,
            IAuditService auditService)
        {
            _context = context;
            _currentUser = currentUser;
            _orderService = orderService;
            _configuration = configuration;
            _receiptPdfService = receiptPdfService;
            _cartService = cartService;
            _auditService = auditService;
        }

        private string Ip => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        private string UA => Request.Headers.UserAgent.ToString();

        public async Task<IActionResult> Index()
        {
            var userId = _currentUser.GetCurrentUserId();
            var orders = await _context.Orders
                .Include(o => o.Property)
                .Where(o => o.TenantId == userId)
                .OrderByDescending(o => o.CreatedAt)
                .ToListAsync();

            return View(orders);
        }

        public async Task<IActionResult> Details(int id)
        {
            var userId = _currentUser.GetCurrentUserId();
            var order = await _context.Orders
                .Include(o => o.Property)
                .Include(o => o.ShippingAddress)
                .Include(o => o.Payments)
                .Include(o => o.StatusHistory)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null) return NotFound();
            if (order.TenantId != userId && !_currentUser.IsAdmin()) return Forbid();

            ViewBag.StripePublishableKey = _configuration["Stripe:PublishableKey"];
            return View(order);
        }

        public async Task<IActionResult> Checkout(int propertyId, DateTime? startDate = null, DateTime? endDate = null, int? units = null, string? notes = null)
        {
            var property = await _context.Properties.FindAsync(propertyId);
            if (property == null) return NotFound();

            if (property.AvailableUnits <= 0)
            {
                TempData["Error"] = "This property has no available units to book.";
                return RedirectToAction("Details", "Properties", new { id = propertyId });
            }

            var userId = _currentUser.GetCurrentUserId();
            ViewBag.Addresses = await _context.ShippingAddresses
                .Where(a => a.UserId == userId)
                .OrderByDescending(a => a.IsDefault)
                .ToListAsync();
            ViewBag.Property = property;
            ViewBag.PrefillStartDate = startDate;
            ViewBag.PrefillEndDate = endDate;
            ViewBag.PrefillUnits = units;
            ViewBag.PrefillNotes = notes;

            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Checkout(int propertyId, int shippingAddressId, DateTime startDate, DateTime endDate, int units, string? notes)
        {
            var userId = _currentUser.GetCurrentUserId();

            var request = new CheckoutRequest
            {
                PropertyId = propertyId,
                TenantId = userId,
                ShippingAddressId = shippingAddressId,
                StartDate = startDate,
                EndDate = endDate,
                Units = units < 1 ? 1 : units,
                Notes = notes
            };

            var (success, error, order) = await _orderService.CreateOrderAsync(request);

            if (!success || order == null)
            {
                ModelState.AddModelError(string.Empty, error ?? "Unable to create the booking.");

                ViewBag.Property = await _context.Properties.FindAsync(propertyId);
                ViewBag.Addresses = await _context.ShippingAddresses
                    .Where(a => a.UserId == userId)
                    .OrderByDescending(a => a.IsDefault)
                    .ToListAsync();
                return View();
            }

            await _cartService.RemoveBookedItemAsync(HttpContext, propertyId, startDate, endDate);
            await _auditService.LogAsync(userId, "Booking Created", $"Order {order.OrderNumber} for property {propertyId} ({startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd} x{units})", Ip, UA);

            return RedirectToAction(nameof(Details), new { id = order.Id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id, string reason)
        {
            var userId = _currentUser.GetCurrentUserId();
            var success = await _orderService.CancelOrderAsync(id, userId, string.IsNullOrWhiteSpace(reason) ? "Cancelled by tenant." : reason);

            if (success)
            {
                await _auditService.LogAsync(userId, "Booking Cancelled", $"Order {id} cancelled: {reason}", Ip, UA);
            }

            TempData[success ? "Message" : "Error"] = success
                ? "Your booking has been cancelled."
                : "This booking can no longer be cancelled (it may already be confirmed or processed).";

            return RedirectToAction(nameof(Details), new { id });
        }

        public async Task<IActionResult> Addresses()
        {
            var userId = _currentUser.GetCurrentUserId();
            var addresses = await _context.ShippingAddresses
                .Where(a => a.UserId == userId)
                .OrderByDescending(a => a.IsDefault)
                .ToListAsync();
            return View(addresses);
        }

        public IActionResult CreateAddress()
        {
            return View(new ShippingAddress());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateAddress([Bind("FullName,PhoneNumber,AddressLine1,AddressLine2,City,State,PostalCode,Country,IsDefault")] ShippingAddress address)
        {
            if (!ModelState.IsValid)
            {
                return View(address);
            }

            var userId = _currentUser.GetCurrentUserId();
            address.UserId = userId;
            address.CreatedAt = DateTime.Now;
            address.UpdatedAt = DateTime.Now;

            if (address.IsDefault)
            {
                await ClearExistingDefaultAsync(userId);
            }

            _context.ShippingAddresses.Add(address);
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Addresses));
        }

        public async Task<IActionResult> EditAddress(int id)
        {
            var userId = _currentUser.GetCurrentUserId();
            var address = await _context.ShippingAddresses
                .FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId);
            if (address == null) return NotFound();
            return View(address);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditAddress(int id, [Bind("Id,FullName,PhoneNumber,AddressLine1,AddressLine2,City,State,PostalCode,Country,IsDefault")] ShippingAddress address)
        {
            if (id != address.Id) return NotFound();

            var userId = _currentUser.GetCurrentUserId();
            var existing = await _context.ShippingAddresses
                .FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId);
            if (existing == null) return NotFound();

            if (!ModelState.IsValid)
            {
                return View(address);
            }

            existing.FullName = address.FullName;
            existing.PhoneNumber = address.PhoneNumber;
            existing.AddressLine1 = address.AddressLine1;
            existing.AddressLine2 = address.AddressLine2;
            existing.City = address.City;
            existing.State = address.State;
            existing.PostalCode = address.PostalCode;
            existing.Country = address.Country;
            existing.UpdatedAt = DateTime.Now;

            if (address.IsDefault && !existing.IsDefault)
            {
                await ClearExistingDefaultAsync(userId);
                existing.IsDefault = true;
            }
            else if (!address.IsDefault)
            {
                existing.IsDefault = false;
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Addresses));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAddress(int id)
        {
            var userId = _currentUser.GetCurrentUserId();
            var address = await _context.ShippingAddresses
                .FirstOrDefaultAsync(a => a.Id == id && a.UserId == userId);

            if (address != null)
            {
                var inUse = await _context.Orders.AnyAsync(o => o.ShippingAddressId == id);
                if (inUse)
                {
                    TempData["Error"] = "This address is linked to an existing booking and cannot be deleted.";
                    return RedirectToAction(nameof(Addresses));
                }

                _context.ShippingAddresses.Remove(address);
                await _context.SaveChangesAsync();
            }

            return RedirectToAction(nameof(Addresses));
        }

        private async Task ClearExistingDefaultAsync(string userId)
        {
            var defaults = await _context.ShippingAddresses
                .Where(a => a.UserId == userId && a.IsDefault)
                .ToListAsync();
            foreach (var d in defaults)
            {
                d.IsDefault = false;
            }
        }

        // GET: Orders/DownloadReceipt/5
        public async Task<IActionResult> DownloadReceipt(int id)
        {
            var userId = _currentUser.GetCurrentUserId();
            var order = await _context.Orders
                .Include(o => o.Tenant)
                .Include(o => o.Property)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null) return NotFound();
            if (order.TenantId != userId && !_currentUser.IsAdmin()) return Forbid();

            if (order.PaymentStatus != OrderPaymentStatus.Paid)
            {
                TempData["Error"] = "Receipt is only available after payment is completed.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var pdfBytes = _receiptPdfService.GenerateReceipt(order);
            return File(pdfBytes, "application/pdf", $"Receipt-{order.OrderNumber}.pdf");
        }
    }
}
