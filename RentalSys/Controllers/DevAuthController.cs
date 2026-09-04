using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RentalSys.Data;
using RentalSys.Models;
using RentalSys.Services;

namespace RentalSys.Controllers
{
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
        public IActionResult SetUser(string userId, string role)
        {
            HttpContext.Session.SetString(CurrentUserService.SessionUserIdKey, userId);
            HttpContext.Session.SetString(CurrentUserService.SessionUserRoleKey, role ?? "Tenant");
            TempData["Message"] = $"Now acting as User #{userId} ({role})";
            return RedirectToAction(nameof(Index));
        }
    }
}