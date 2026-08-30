using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RentalSys.Data;
using RentalSys.Services;

namespace RentalSys.Controllers
{
    // TEMPORARY controller for testing the Ordering/Booking Management feature only.
    // Safe to delete once the auth team ships real login.
    public class DevAuthController : Controller
    {
        private readonly ApplicationDbContext _context;

        public DevAuthController(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IActionResult> Index()
        {
            ViewBag.Users = await _context.Users.OrderBy(u => u.Id).ToListAsync();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult SetUser(int userId, string role)
        {
            HttpContext.Session.SetInt32(CurrentUserService.SessionUserIdKey, userId);
            HttpContext.Session.SetString(CurrentUserService.SessionUserRoleKey, role ?? "Tenant");
            TempData["Message"] = $"Now acting as User #{userId} ({role})";
            return RedirectToAction(nameof(Index));
        }
    }
}
