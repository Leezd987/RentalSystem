using RentalSys.Models.Entities;

namespace RentalSys.Services
{
    public interface IAuditService
    {
        Task LogAsync(string? userId, string action, string? description = null, string? ipAddress = null, string? userAgent = null, string? additionalData = null);
        Task<(List<AuditLog> logs, int totalCount)> SearchAsync(string? search, string? action, string? userId, DateTime? dateFrom, DateTime? dateTo, string? sortBy, int page, int pageSize);
    }
}
