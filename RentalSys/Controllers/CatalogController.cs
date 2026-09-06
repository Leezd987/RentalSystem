using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using QRCoder;
using RentalSys.Data;
using RentalSys.Models.Entities;
using RentalSys.Services;

namespace RentalSys.Controllers
{
    [AllowAnonymous]
    public class CatalogController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ICatalogService _catalogService;
        private readonly IOrderService _orderService;
        private readonly IWishlistService _wishlistService;
        private readonly ICurrentUserService _currentUser;
        private readonly IAuditService _auditService;

        public CatalogController(
            ApplicationDbContext context,
            ICatalogService catalogService,
            IOrderService orderService,
            IWishlistService wishlistService,
            ICurrentUserService currentUser,
            IAuditService auditService)
        {
            _context = context;
            _catalogService = catalogService;
            _orderService = orderService;
            _wishlistService = wishlistService;
            _currentUser = currentUser;
            _auditService = auditService;
        }

        private string Ip => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        private string UA => Request.Headers.UserAgent.ToString();

        [HttpGet]
        public async Task<IActionResult> Index(string? search, int? categoryId, string? location)
        {
            ViewBag.Categories = await _context.Categories
                .Where(c => c.IsActive)
                .OrderBy(c => c.DisplayOrder)
                .ToListAsync();

            ViewBag.TopRated = await _catalogService.GetTopRatedAsync(4);
            ViewBag.Featured = await _catalogService.GetFeaturedAsync(4);
            ViewBag.RecentViewed = await _catalogService.GetByIdsAsync(GetRecentViewedIds());
            ViewBag.WishlistedIds = await GetWishlistedIdsAsync();

            var (items, totalCount) = await _catalogService.SearchAsync(search, categoryId, null, null, location, null, 1, 8);
            ViewBag.InitialItems = items;
            ViewBag.InitialTotal = totalCount;
            ViewBag.InitialPages = (int)Math.Ceiling(totalCount / (double)8);
            ViewBag.SearchTerm = search;
            ViewBag.CategoryId = categoryId;
            ViewBag.Location = location;

            return View();
        }

        [HttpGet]
        public async Task<IActionResult> List(string? search, int? categoryId, decimal? minPrice, decimal? maxPrice, string? location, string? sortBy, int page = 1, int pageSize = 8)
        {
            var (items, totalCount) = await _catalogService.SearchAsync(search, categoryId, minPrice, maxPrice, location, sortBy, page, pageSize);

            ViewBag.CurrentPage = page;
            ViewBag.TotalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
            ViewBag.TotalCount = totalCount;
            ViewBag.SearchTerm = search;
            ViewBag.CategoryId = categoryId;
            ViewBag.MinPrice = minPrice;
            ViewBag.MaxPrice = maxPrice;
            ViewBag.Location = location;
            ViewBag.SortBy = sortBy;
            ViewBag.WishlistedIds = await GetWishlistedIdsAsync();

            return PartialView("_PropertyCardGridPartial", items);
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var property = await _catalogService.GetByIdAsync(id);
            if (property == null) return NotFound();

            property.ViewCount += 1;
            await _context.SaveChangesAsync();

            TrackRecentView(id);

            ViewBag.Reviews = await _catalogService.GetReviewsAsync(id);
            ViewBag.HasReviewed = User.Identity?.IsAuthenticated == true &&
                                  await _catalogService.HasReviewedAsync(id, _currentUser.GetCurrentUserId());
            ViewBag.Wishlisted = await GetWishlistedIdsAsync();

            return View(property);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddReview(int propertyId, int rating, string? comment)
        {
            var userId = _currentUser.GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return Challenge();

            var (success, error) = await _catalogService.AddReviewAsync(propertyId, userId, rating, comment);
            if (!success)
            {
                TempData["Error"] = error ?? "Unable to save review.";
            }
            else
            {
                await _auditService.LogAsync(userId, "Review Added", $"Rating {rating} for property {propertyId}", Ip, UA);
            }

            return RedirectToAction(nameof(Details), new { id = propertyId });
        }

        [HttpGet]
        public async Task<IActionResult> CheckAvailability(int propertyId, DateTime startDate, DateTime endDate, int units = 1)
        {
            var (available, message, availableUnits) = await _orderService.CheckAvailabilityAsync(propertyId, startDate, endDate, units);
            return Json(new { available, message, availableUnits });
        }

        [HttpGet]
        public async Task<IActionResult> MapData()
        {
            var properties = await _context.Properties
                .AsNoTracking()
                .Where(p => p.Status != PropertyStatus.Maintenance)
                .Select(p => new
                {
                    p.Id,
                    p.Title,
                    p.Price,
                    p.Latitude,
                    p.Longitude,
                    url = Url.Action(nameof(Details), "Catalog", new { id = p.Id })
                })
                .ToListAsync();

            return Json(properties);
        }

        [HttpGet]
        public async Task<IActionResult> QR(int id)
        {
            var property = await _context.Properties
                .Include(p => p.Category)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (property == null) return NotFound();

            var absoluteUrl = $"{Request.Scheme}://{Request.Host}{Url.Action(nameof(Details), "Catalog", new { id = property.Id })}";
            var qrContent = $"Property: {property.Title}\n" +
                            $"Address: {property.Address}\n" +
                            $"Price: RM {property.Price}\n" +
                            $"Category: {property.Category?.Name}\n" +
                            $"Status: {property.Status}\n" +
                            $"View at: {absoluteUrl}";

            using var qrGenerator = new QRCodeGenerator();
            var qrCodeData = qrGenerator.CreateQrCode(qrContent, QRCodeGenerator.ECCLevel.Q);
            using var qrCode = new QRCode(qrCodeData);
            using var qrBitmap = qrCode.GetGraphic(12);
            using var ms = new MemoryStream();
            qrBitmap.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
            return File(ms.ToArray(), "image/png");
        }

        private const string RecentViewedKey = "RecentPropertyIds";

        private List<int> GetRecentViewedIds()
        {
            var raw = HttpContext.Session.GetString(RecentViewedKey);
            if (string.IsNullOrEmpty(raw)) return new List<int>();

            return raw.Split(',', StringSplitOptions.RemoveEmptyEntries)
                .Select(s => int.TryParse(s, out var id) ? id : (int?)null)
                .Where(id => id.HasValue)
                .Select(id => id!.Value)
                .ToList();
        }

        private void TrackRecentView(int id)
        {
            var ids = GetRecentViewedIds();
            ids.Remove(id);
            ids.Insert(0, id);

            if (ids.Count > 6) ids = ids.Take(6).ToList();

            HttpContext.Session.SetString(RecentViewedKey, string.Join(',', ids));
        }

        private async Task<HashSet<int>> GetWishlistedIdsAsync()
        {
            var result = new HashSet<int>();
            if (User.Identity?.IsAuthenticated != true) return result;

            var userId = _currentUser.GetCurrentUserId();
            if (string.IsNullOrEmpty(userId)) return result;

            var ids = await _context.WishlistItems
                .Where(w => w.UserId == userId)
                .Select(w => w.PropertyId)
                .ToListAsync();

            return ids.ToHashSet();
        }
    }
}