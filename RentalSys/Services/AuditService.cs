using Microsoft.EntityFrameworkCore;
using RentalSys.Data;
using RentalSys.Models.Entities;

namespace RentalSys.Services
{
    public class AuditService : IAuditService
    {
        private readonly ApplicationDbContext _context;

        public AuditService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task LogAsync(string? userId, string action, string? description = null,
            string? ipAddress = null, string? userAgent = null, string? additionalData = null)
        {
            var log = new AuditLog
            {
                UserId = userId,
                Action = action,
                Description = description,
                IpAddress = ipAddress,
                UserAgent = userAgent,
                AdditionalData = additionalData,
                PerformedAt = DateTime.UtcNow
            };

            _context.AuditLogs.Add(log);

            try
            {
                await _context.SaveChangesAsync();
            }
            catch
            {
                _context.Entry(log).State = Microsoft.EntityFrameworkCore.EntityState.Detached;
            }
        }

        public async Task<(List<AuditLog> logs, int totalCount)> SearchAsync(
            string? search, string? action, string? userId, DateTime? dateFrom, DateTime? dateTo,
            string? sortBy, int page, int pageSize)
        {
            var query = _context.AuditLogs
                .Include(l => l.User)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.ToLower();
                query = query.Where(l =>
                    (l.User != null && (l.User.UserName!.ToLower().Contains(term) || l.User.Email!.ToLower().Contains(term))) ||
                    l.Action.ToLower().Contains(term) ||
                    (l.Description != null && l.Description.ToLower().Contains(term)) ||
                    (l.IpAddress != null && l.IpAddress.ToLower().Contains(term)));
            }

            if (!string.IsNullOrWhiteSpace(action))
                query = query.Where(l => l.Action == action);

            if (!string.IsNullOrWhiteSpace(userId))
                query = query.Where(l => l.UserId == userId);

            if (dateFrom.HasValue)
                query = query.Where(l => l.PerformedAt >= dateFrom.Value);

            if (dateTo.HasValue)
                query = query.Where(l => l.PerformedAt <= dateTo.Value.AddDays(1));

            var totalCount = await query.CountAsync();

            query = sortBy switch
            {
                "date" => query.OrderBy(l => l.PerformedAt),
                "action" => query.OrderBy(l => l.Action),
                "action_desc" => query.OrderByDescending(l => l.Action),
                "user" => query.OrderBy(l => l.User!.UserName),
                _ => query.OrderByDescending(l => l.PerformedAt)
            };

            var logs = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (logs, totalCount);
        }
    }
}
