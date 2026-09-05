using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RentalSys.Data;
using RentalSys.Models.Entities;
using RentalSys.Services;

namespace RentalSys.Controllers
{
    [Authorize(Roles = "Admin")]
    [Route("Admin/Orders")]
    public class AdminOrdersController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ICurrentUserService _currentUser;
        private readonly IOrderService _orderService;

        public AdminOrdersController(
            ApplicationDbContext context,
            ICurrentUserService currentUser,
            IOrderService orderService)
        {
            _context = context;
            _currentUser = currentUser;
            _orderService = orderService;
        }

        [HttpGet("")]
        public async Task<IActionResult> Index(OrderStatus? status, string? search, string sortBy = "date_desc", int page = 1)
        {
            if (!_currentUser.IsAdmin()) return Forbid();

            const int pageSize = 10;

            var query = _context.Orders
                .Include(o => o.Tenant)
                .Include(o => o.Property)
                .AsQueryable();

            if (status.HasValue)
            {
                query = query.Where(o => o.Status == status.Value);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(o =>
                    o.OrderNumber.Contains(term) ||
                    (o.Tenant.FirstName != null && o.Tenant.FirstName.Contains(term)) ||
                    (o.Tenant.LastName != null && o.Tenant.LastName.Contains(term)) ||
                    (o.Property.Title != null && o.Property.Title.Contains(term)));
            }

            query = sortBy switch
            {
                "date_asc" => query.OrderBy(o => o.CreatedAt),
                "amount_asc" => query.OrderBy(o => o.TotalAmount),
                "amount_desc" => query.OrderByDescending(o => o.TotalAmount),
                "status" => query.OrderBy(o => o.Status),
                _ => query.OrderByDescending(o => o.CreatedAt),
            };

            var totalCount = await query.CountAsync();
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
            page = Math.Clamp(page, 1, totalPages);

            var orders = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            ViewBag.SelectedStatus = status;
            ViewBag.Search = search;
            ViewBag.SortBy = sortBy;
            ViewBag.Page = page;
            ViewBag.TotalPages = totalPages;
            ViewBag.StatusCounts = await _context.Orders
                .GroupBy(o => o.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToDictionaryAsync(g => g.Status, g => g.Count);

            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
            {
                return PartialView("_OrdersTablePartial", orders);
            }

            return View(orders);
        }

        [HttpGet("Details/{id:int}")]
        public async Task<IActionResult> Details(int id)
        {
            if (!_currentUser.IsAdmin()) return Forbid();

            var order = await _context.Orders
                .Include(o => o.Tenant)
                .Include(o => o.Property)
                .Include(o => o.ShippingAddress)
                .Include(o => o.Payments)
                .Include(o => o.StatusHistory)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null) return NotFound();
            return View(order);
        }

        [HttpPost("UpdateStatus/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateStatus(int id, OrderStatus newStatus, string? notes)
        {
            if (!_currentUser.IsAdmin()) return Forbid();

            var adminId = _currentUser.GetCurrentUserId();
            var success = await _orderService.UpdateStatusAsync(id, newStatus, adminId, notes);

            TempData[success ? "Message" : "Error"] = success
                ? $"Order status updated to {newStatus}."
                : "Failed to update order status.";

            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpGet("Charts")]
        public IActionResult Charts()
        {
            if (!_currentUser.IsAdmin()) return Forbid();
            return View();
        }

        [HttpGet("ChartData")]
        public async Task<IActionResult> ChartData()
        {
            if (!_currentUser.IsAdmin()) return Forbid();

            var since = DateTime.Now.AddDays(-30).Date;

            var paidOrders = await _context.Orders
                .Where(o => o.PaymentStatus == OrderPaymentStatus.Paid && o.CreatedAt >= since)
                .ToListAsync();

            var dailySales = paidOrders
                .GroupBy(o => o.CreatedAt.Date)
                .Select(g => new { Date = g.Key.ToString("yyyy-MM-dd"), Total = g.Sum(o => o.TotalAmount) })
                .OrderBy(g => g.Date)
                .ToList();

            var statusBreakdown = await _context.Orders
                .GroupBy(o => o.Status)
                .Select(g => new { Status = g.Key.ToString(), Count = g.Count() })
                .ToListAsync();

            var topProperties = await _context.Orders
                .Where(o => o.PaymentStatus == OrderPaymentStatus.Paid)
                .Include(o => o.Property)
                .GroupBy(o => o.Property.Title)
                .Select(g => new { Property = g.Key, Revenue = g.Sum(o => o.TotalAmount) })
                .OrderByDescending(g => g.Revenue)
                .Take(5)
                .ToListAsync();

            return Json(new
            {
                dailySales,
                statusBreakdown,
                topProperties,
                totalRevenue = paidOrders.Sum(o => o.TotalAmount),
                totalOrders = await _context.Orders.CountAsync()
            });
        }

        // POST: Admin/Orders/ClearAllBookings
        // Dev/testing utility: wipes all Order-related test data.
        // Does NOT touch Users, Properties, Categories, Cart, Catalog, etc.
        [HttpPost("ClearAllBookings")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ClearAllBookings()
        {
            if (!_currentUser.IsAdmin()) return Forbid();

            await _context.Database.ExecuteSqlRawAsync("DELETE FROM OrderStatusHistories");
            await _context.Database.ExecuteSqlRawAsync("DELETE FROM Payments");
            await _context.Database.ExecuteSqlRawAsync("DELETE FROM Orders");

            // Since bookings are gone, reset every property's stock back to full
            // (any units that were deducted by now-deleted orders are restored).
            var properties = await _context.Properties.ToListAsync();
            foreach (var property in properties)
            {
                property.AvailableUnits = property.TotalUnits;
                property.Status = PropertyStatus.Available;
                property.UpdatedAt = DateTime.Now;
            }
            await _context.SaveChangesAsync();

            TempData["Message"] = "All bookings have been cleared and property availability reset.";
            return RedirectToAction(nameof(Index));
        }
    }
}
