using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RentalSys.Data;
using RentalSys.Services;

namespace RentalSys.Controllers
{
    [AllowAnonymous]
    public class CartController : Controller
    {
        private readonly ICartService _cartService;
        private readonly ICurrentUserService _currentUser;
        private readonly IAuditService _auditService;
        private readonly ApplicationDbContext _context;

        public CartController(ICartService cartService, ICurrentUserService currentUser, IAuditService auditService, ApplicationDbContext context)
        {
            _cartService = cartService;
            _currentUser = currentUser;
            _auditService = auditService;
            _context = context;
        }

        private string Ip => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        private string UA => Request.Headers.UserAgent.ToString();

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var (items, _) = await _cartService.GetItemsAsync(HttpContext);
            return View(items);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(int propertyId, DateTime? startDate, DateTime? endDate, int units = 1, string? notes = null)
        {
            var start = startDate ?? DateTime.Today;
            var end = endDate ?? start.AddDays(1);

            var userId = User.Identity?.IsAuthenticated == true ? _currentUser.GetCurrentUserId() : null;

            var (success, error) = await _cartService.AddItemAsync(HttpContext, userId, propertyId, start, end, units, notes);
            if (success)
            {
                await _auditService.LogAsync(userId, "Cart Item Added", $"Property {propertyId} for {start:yyyy-MM-dd} to {end:yyyy-MM-dd} x{units}", Ip, UA);
            }

            var count = await _cartService.GetCartCountAsync(HttpContext);
            return success
                ? Json(new { success = true, count })
                : Json(new { success = false, error });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Update(int itemId, int? units, DateTime? startDate, DateTime? endDate)
        {
            var (success, error) = await _cartService.UpdateItemAsync(HttpContext, itemId, units, startDate, endDate);
            var count = await _cartService.GetCartCountAsync(HttpContext);

            if (success)
            {
                var userId = User.Identity?.IsAuthenticated == true ? _currentUser.GetCurrentUserId() : null;
                await _auditService.LogAsync(userId, "Cart Item Updated", $"Cart item {itemId} -> {startDate:yyyy-MM-dd} to {endDate:yyyy-MM-dd} x{units}", Ip, UA);
            }

            return success
                ? Json(new { success = true, count })
                : Json(new { success = false, error });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remove(int itemId)
        {
            var removed = await _cartService.RemoveItemAsync(HttpContext, itemId);
            var count = await _cartService.GetCartCountAsync(HttpContext);

            if (removed)
            {
                var userId = User.Identity?.IsAuthenticated == true ? _currentUser.GetCurrentUserId() : null;
                await _auditService.LogAsync(userId, "Cart Item Removed", $"Cart item {itemId}", Ip, UA);
            }

            return Json(new { success = removed, count });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveForLater(int itemId, bool saved)
        {
            var updated = await _cartService.SetSavedForLaterAsync(HttpContext, itemId, saved);
            var count = await _cartService.GetCartCountAsync(HttpContext);

            if (updated)
            {
                var userId = User.Identity?.IsAuthenticated == true ? _currentUser.GetCurrentUserId() : null;
                await _auditService.LogAsync(userId, saved ? "Cart Item Saved For Later" : "Cart Item Moved To Cart", $"Cart item {itemId}", Ip, UA);
            }

            return Json(new { success = updated, count });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Clear()
        {
            var userId = User.Identity?.IsAuthenticated == true ? _currentUser.GetCurrentUserId() : null;
            var sessionId = await Task.FromResult(_cartService.GetOrCreateSessionId(HttpContext));
            var items = await _context.CartItems
                .Where(c => c.SessionId == sessionId)
                .ToListAsync();

            _context.CartItems.RemoveRange(items);
            await _context.SaveChangesAsync();

            var count = await _cartService.GetCartCountAsync(HttpContext);
            await _auditService.LogAsync(userId, "Cart Cleared", null, Ip, UA);
            return Json(new { success = true, count });
        }

        [HttpGet]
        public async Task<IActionResult> Book(int id)
        {
            var item = await FindItemAsync(id);
            if (item == null) return NotFound();

            return RedirectToAction("Checkout", "Orders", new
            {
                propertyId = item.PropertyId,
                startDate = item.StartDate.ToString("yyyy-MM-dd"),
                endDate = item.EndDate.ToString("yyyy-MM-dd"),
                units = item.Units,
                notes = item.Notes ?? ""
            });
        }

        [HttpGet]
        public async Task<IActionResult> AddFromQr(int propertyId)
        {
            var start = DateTime.Today;
            var end = start.AddDays(1);
            var userId = User.Identity?.IsAuthenticated == true ? _currentUser.GetCurrentUserId() : null;

            var (success, error) = await _cartService.AddItemAsync(HttpContext, userId, propertyId, start, end, 1, null);
            TempData[success ? "Success" : "Error"] = success
                ? "Property added to your cart."
                : error ?? "Unable to add the property to your cart.";

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Count()
        {
            var count = await _cartService.GetCartCountAsync(HttpContext);
            return Json(new { count });
        }

        private async Task<Models.Entities.CartItem?> FindItemAsync(int id)
        {
            var sessionId = _cartService.GetOrCreateSessionId(HttpContext);
            return await _context.CartItems
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == id && c.SessionId == sessionId);
        }
    }
}