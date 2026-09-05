using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalSys.Services;

namespace RentalSys.Controllers
{
    [Authorize]
    public class WishlistController : Controller
    {
        private readonly IWishlistService _wishlistService;
        private readonly ICartService _cartService;
        private readonly ICurrentUserService _currentUser;
        private readonly IAuditService _auditService;

        public WishlistController(IWishlistService wishlistService, ICartService cartService, ICurrentUserService currentUser, IAuditService auditService)
        {
            _wishlistService = wishlistService;
            _cartService = cartService;
            _currentUser = currentUser;
            _auditService = auditService;
        }

        private string Ip => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        private string UA => Request.Headers.UserAgent.ToString();

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = _currentUser.GetCurrentUserId();
            var items = await _wishlistService.GetItemsAsync(userId);
            var count = await _cartService.GetCartCountAsync(HttpContext);
            ViewBag.CartCount = count;
            return View(items);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(int propertyId)
        {
            var userId = _currentUser.GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            await _wishlistService.AddAsync(userId, propertyId);
            var count = await _wishlistService.GetCountAsync(userId);
            await _auditService.LogAsync(userId, "Wishlist Added", $"Property {propertyId}", Ip, UA);

            return Json(new { success = true, count });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Remove(int propertyId)
        {
            var userId = _currentUser.GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            await _wishlistService.RemoveAsync(userId, propertyId);
            var count = await _wishlistService.GetCountAsync(userId);
            await _auditService.LogAsync(userId, "Wishlist Removed", $"Property {propertyId}", Ip, UA);

            return Json(new { success = true, count });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MoveToCart(int propertyId, DateTime? startDate = null, DateTime? endDate = null)
        {
            var userId = _currentUser.GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var start = startDate ?? DateTime.Today;
            var end = endDate ?? start.AddDays(1);

            var (success, error) = await _cartService.AddItemAsync(HttpContext, userId, propertyId, start, end, 1, null);

            if (success)
            {
                await _wishlistService.RemoveAsync(userId, propertyId);
                var count = await _cartService.GetCartCountAsync(HttpContext);
                await _auditService.LogAsync(userId, "Wishlist Moved To Cart", $"Property {propertyId}", Ip, UA);
                return Json(new { success = true, count });
            }

            return Json(new { success = false, error = error ?? "Unable to move the item to your cart." });
        }
    }
}