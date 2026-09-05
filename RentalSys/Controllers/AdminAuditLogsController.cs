using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RentalSys.Data;
using RentalSys.Services;

namespace RentalSys.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminAuditLogsController : Controller
    {
        private readonly IAuditService _auditService;
        private readonly ApplicationDbContext _context;

        public AdminAuditLogsController(IAuditService auditService, ApplicationDbContext context)
        {
            _auditService = auditService;
            _context = context;
        }

        public IActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> List(string? search, string? actionFilter, string? userId,
            string? dateFrom, string? dateTo, string? sortBy, int page = 1, int pageSize = 15)
        {
            DateTime? from = null;
            DateTime? to = null;

            if (!string.IsNullOrWhiteSpace(dateFrom) && DateTime.TryParse(dateFrom, out var f))
                from = f;

            if (!string.IsNullOrWhiteSpace(dateTo) && DateTime.TryParse(dateTo, out var t))
                to = t;

            var (logs, totalCount) = await _auditService.SearchAsync(
                search, actionFilter, userId, from, to, sortBy, page, pageSize);

            var viewModels = logs.Select(l => new
            {
                id = l.Id,
                userName = l.User?.UserName ?? "System",
                email = l.User?.Email ?? "",
                action = l.Action,
                description = l.Description ?? "",
                ipAddress = l.IpAddress ?? "",
                performedAt = l.PerformedAt.ToString("dd MMM yyyy HH:mm:ss")
            }).ToList();

            return Json(new
            {
                logs = viewModels,
                totalCount,
                totalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
                currentPage = page
            });
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var (logs, _) = await _auditService.SearchAsync(null, null, null, null, null, null, 1, 1000);
            var log = logs.FirstOrDefault(l => l.Id == id);
            if (log == null) return NotFound();
            return View(log);
        }
    }
}
