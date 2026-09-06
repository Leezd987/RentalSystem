using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RentalSys.Data;
using RentalSys.Models;
using RentalSys.Models.Entities;
using RentalSys.Models.ViewModels;
using RentalSys.Services;
using System.Diagnostics;

namespace RentalSys.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly ICatalogService _catalogService;
        private readonly ICurrentUserService _currentUser;

        public HomeController(
            ApplicationDbContext context,
            ICatalogService catalogService,
            ICurrentUserService currentUser)
        {
            _context = context;
            _catalogService = catalogService;
            _currentUser = currentUser;
        }

        public async Task<IActionResult> Index()
        {
            ViewBag.Featured = await _catalogService.GetFeaturedAsync(4);
            ViewBag.TopRated = await _catalogService.GetTopRatedAsync(4);
            ViewBag.WishlistedIds = await GetWishlistedIdsAsync();

            var categories = await _context.Categories
                .AsNoTracking()
                .Where(c => c.IsActive && c.ParentCategoryId == null)
                .OrderBy(c => c.DisplayOrder)
                .ThenBy(c => c.Name)
                .Select(c => new CategoryTileDto
                {
                    Id = c.Id,
                    Name = c.Name,
                    PropertyCount = c.Properties.Count(p => p.Status != PropertyStatus.Maintenance)
                })
                .ToListAsync();

            foreach (var c in categories)
            {
                c.Icon = GetCategoryIcon(c.Name);
            }

            ViewBag.Categories = categories;

            ViewBag.Stats = new
            {
                Properties = await _context.Properties.CountAsync(p => p.Status != PropertyStatus.Maintenance),
                Categories = await _context.Categories.CountAsync(c => c.IsActive),
                Reviews = await _context.Reviews.CountAsync()
            };

            return View();
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }

        private static string GetCategoryIcon(string name)
        {
            var key = name.Trim().ToLowerInvariant();

            if (key.Contains("apartment")) return "bi-building";
            if (key.Contains("condo")) return "bi-buildings";
            if (key.Contains("villa")) return "bi-house-heart";
            if (key.Contains("house") || key.Contains("homestay")) return "bi-house-door";
            if (key.Contains("hotel")) return "bi-h-square";
            if (key.Contains("resort")) return "bi-tree";
            if (key.Contains("hostel") || key.Contains("dorm")) return "bi-people";
            if (key.Contains("land") || key.Contains("plot")) return "bi-signpost-split";
            if (key.Contains("shop")) return "bi-shop";
            return "bi-house-door";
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