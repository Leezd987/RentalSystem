using Microsoft.EntityFrameworkCore;
using RentalSys.Data;
using RentalSys.Models.Entities;

namespace RentalSys.Services
{
    public interface ICartService
    {
        string GetOrCreateSessionId(HttpContext httpContext);
        Task<(List<CartItem> Items, int ExpiredRemoved)> GetItemsAsync(HttpContext httpContext);
        Task<int> GetCartCountAsync(HttpContext httpContext);
        Task<(bool Success, string? ErrorMessage)> AddItemAsync(HttpContext httpContext, string? userId, int propertyId, DateTime startDate, DateTime endDate, int units, string? notes);
        Task<(bool Success, string? ErrorMessage)> UpdateItemAsync(HttpContext httpContext, int itemId, int? units, DateTime? startDate, DateTime? endDate);
        Task<bool> RemoveItemAsync(HttpContext httpContext, int itemId);
        Task<bool> RemoveBookedItemAsync(HttpContext httpContext, int propertyId, DateTime startDate, DateTime endDate);
        Task<bool> SetSavedForLaterAsync(HttpContext httpContext, int itemId, bool saved);
        Task ClearExpiredAsync(HttpContext httpContext);
    }

    public class CartService : ICartService
    {
        private const string SessionIdKey = "CartSessionId";
        private const string CartCountKey = "CartCount";

        private readonly ApplicationDbContext _context;
        private readonly IOrderService _orderService;
        private readonly IConfiguration _configuration;

        public CartService(ApplicationDbContext context, IOrderService orderService, IConfiguration configuration)
        {
            _context = context;
            _orderService = orderService;
            _configuration = configuration;
        }

        private int ExpiryMinutes => _configuration.GetValue<int>("Cart:ExpiryMinutes", 60);

        public string GetOrCreateSessionId(HttpContext httpContext)
        {
            var sessionId = httpContext.Session.GetString(SessionIdKey);
            if (string.IsNullOrEmpty(sessionId))
            {
                sessionId = Guid.NewGuid().ToString("N");
                httpContext.Session.SetString(SessionIdKey, sessionId);
            }
            return sessionId;
        }

        public async Task ClearExpiredAsync(HttpContext httpContext)
        {
            var sessionId = GetOrCreateSessionId(httpContext);
            var cutoff = DateTime.UtcNow;
            var expired = await _context.CartItems
                .Where(c => c.SessionId == sessionId && !c.IsSavedForLater && c.ExpiresAt < cutoff)
                .ToListAsync();

            if (expired.Count > 0)
            {
                _context.CartItems.RemoveRange(expired);
                await _context.SaveChangesAsync();
                await RefreshCountAsync(httpContext, sessionId);
            }
        }

        public async Task<(List<CartItem> Items, int ExpiredRemoved)> GetItemsAsync(HttpContext httpContext)
        {
            await ClearExpiredAsync(httpContext);

            var sessionId = GetOrCreateSessionId(httpContext);
            var items = await _context.CartItems
                .Include(c => c.Property)
                    .ThenInclude(p => p.Photos)
                .Include(c => c.Property)
                    .ThenInclude(p => p.Category)
                .Where(c => c.SessionId == sessionId)
                .OrderByDescending(c => c.IsSavedForLater)
                .ThenBy(c => c.CreatedAt)
                .ToListAsync();

            return (items, 0);
        }

        public async Task<int> GetCartCountAsync(HttpContext httpContext)
        {
            var sessionId = GetOrCreateSessionId(httpContext);
            return await _context.CartItems
                .Where(c => c.SessionId == sessionId && !c.IsSavedForLater)
                .CountAsync();
        }

        public async Task<(bool Success, string? ErrorMessage)> AddItemAsync(HttpContext httpContext, string? userId, int propertyId, DateTime startDate, DateTime endDate, int units, string? notes)
        {
            units = units < 1 ? 1 : units;

            var (available, message, _) = await _orderService.CheckAvailabilityAsync(propertyId, startDate, endDate, units);
            if (!available)
            {
                return (false, message);
            }

            var sessionId = GetOrCreateSessionId(httpContext);

            var existing = await _context.CartItems
                .FirstOrDefaultAsync(c => c.SessionId == sessionId &&
                                          c.PropertyId == propertyId &&
                                          c.StartDate.Date == startDate.Date &&
                                          c.EndDate.Date == endDate.Date);

            if (existing != null)
            {
                var (availableUpdate, messageUpdate, _) = await _orderService.CheckAvailabilityAsync(propertyId, startDate, endDate, units + existing.Units);
                if (!availableUpdate)
                {
                    return (false, messageUpdate);
                }

                existing.Units = Math.Min(existing.Units + units, 9999);
                existing.Notes = string.IsNullOrWhiteSpace(notes) ? existing.Notes : notes;
                existing.ExpiresAt = DateTime.UtcNow.AddMinutes(ExpiryMinutes);
            }
            else
            {
                _context.CartItems.Add(new CartItem
                {
                    SessionId = sessionId,
                    UserId = userId,
                    PropertyId = propertyId,
                    StartDate = startDate.Date,
                    EndDate = endDate.Date,
                    Units = Math.Min(units, 9999),
                    Notes = notes,
                    IsSavedForLater = false,
                    CreatedAt = DateTime.UtcNow,
                    ExpiresAt = DateTime.UtcNow.AddMinutes(ExpiryMinutes)
                });
            }

            await _context.SaveChangesAsync();
            await RefreshCountAsync(httpContext, sessionId);
            return (true, null);
        }

        public async Task<(bool Success, string? ErrorMessage)> UpdateItemAsync(HttpContext httpContext, int itemId, int? units, DateTime? startDate, DateTime? endDate)
        {
            var sessionId = GetOrCreateSessionId(httpContext);
            var item = await _context.CartItems
                .FirstOrDefaultAsync(c => c.Id == itemId && c.SessionId == sessionId);

            if (item == null) return (false, "Cart item not found.");

            var newStart = startDate ?? item.StartDate;
            var newEnd = endDate ?? item.EndDate;
            var newUnits = units.HasValue && units.Value > 0 ? units.Value : item.Units;

            var (available, message, _) = await _orderService.CheckAvailabilityAsync(item.PropertyId, newStart, newEnd, newUnits);
            if (!available)
            {
                return (false, message);
            }

            item.StartDate = newStart.Date;
            item.EndDate = newEnd.Date;
            item.Units = newUnits;
            item.ExpiresAt = DateTime.UtcNow.AddMinutes(ExpiryMinutes);

            await _context.SaveChangesAsync();
            return (true, null);
        }

        public async Task<bool> RemoveItemAsync(HttpContext httpContext, int itemId)
        {
            var sessionId = GetOrCreateSessionId(httpContext);
            var item = await _context.CartItems
                .FirstOrDefaultAsync(c => c.Id == itemId && c.SessionId == sessionId);

            if (item == null) return false;

            _context.CartItems.Remove(item);
            await _context.SaveChangesAsync();
            await RefreshCountAsync(httpContext, sessionId);
            return true;
        }

        public async Task<bool> RemoveBookedItemAsync(HttpContext httpContext, int propertyId, DateTime startDate, DateTime endDate)
        {
            var sessionId = GetOrCreateSessionId(httpContext);
            var items = await _context.CartItems
                .Where(c => c.SessionId == sessionId &&
                            !c.IsSavedForLater &&
                            c.PropertyId == propertyId &&
                            c.StartDate.Date == startDate.Date &&
                            c.EndDate.Date == endDate.Date)
                .ToListAsync();

            if (items.Count == 0) return false;

            _context.CartItems.RemoveRange(items);
            await _context.SaveChangesAsync();
            await RefreshCountAsync(httpContext, sessionId);
            return true;
        }

        public async Task<bool> SetSavedForLaterAsync(HttpContext httpContext, int itemId, bool saved)
        {
            var sessionId = GetOrCreateSessionId(httpContext);
            var item = await _context.CartItems
                .FirstOrDefaultAsync(c => c.Id == itemId && c.SessionId == sessionId);

            if (item == null) return false;

            item.IsSavedForLater = saved;
            item.ExpiresAt = DateTime.UtcNow.AddMinutes(ExpiryMinutes);

            await _context.SaveChangesAsync();
            await RefreshCountAsync(httpContext, sessionId);
            return true;
        }

        private async Task RefreshCountAsync(HttpContext httpContext, string sessionId)
        {
            var count = await _context.CartItems
                .Where(c => c.SessionId == sessionId && !c.IsSavedForLater)
                .CountAsync();
            httpContext.Session.SetInt32(CartCountKey, count);
        }
    }
}