using Microsoft.EntityFrameworkCore;
using RentalSys.Data;
using RentalSys.Models.Entities;

namespace RentalSys.Services
{
    public interface IWishlistService
    {
        Task<List<WishlistItem>> GetItemsAsync(string userId);
        Task<int> GetCountAsync(string userId);
        Task<bool> IsWishlistedAsync(string userId, int propertyId);
        Task<bool> AddAsync(string userId, int propertyId);
        Task<bool> RemoveAsync(string userId, int propertyId);
    }

    public class WishlistService : IWishlistService
    {
        private readonly ApplicationDbContext _context;

        public WishlistService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<WishlistItem>> GetItemsAsync(string userId)
        {
            return await _context.WishlistItems
                .Include(w => w.Property)
                    .ThenInclude(p => p.Photos)
                .Include(w => w.Property)
                    .ThenInclude(p => p.Category)
                .Where(w => w.UserId == userId)
                .OrderByDescending(w => w.CreatedAt)
                .ToListAsync();
        }

        public async Task<int> GetCountAsync(string userId)
        {
            return await _context.WishlistItems.CountAsync(w => w.UserId == userId);
        }

        public async Task<bool> IsWishlistedAsync(string userId, int propertyId)
        {
            return await _context.WishlistItems.AnyAsync(w => w.UserId == userId && w.PropertyId == propertyId);
        }

        public async Task<bool> AddAsync(string userId, int propertyId)
        {
            var exists = await _context.WishlistItems
                .AnyAsync(w => w.UserId == userId && w.PropertyId == propertyId);
            if (exists) return true;

            _context.WishlistItems.Add(new WishlistItem
            {
                UserId = userId,
                PropertyId = propertyId,
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> RemoveAsync(string userId, int propertyId)
        {
            var item = await _context.WishlistItems
                .FirstOrDefaultAsync(w => w.UserId == userId && w.PropertyId == propertyId);
            if (item == null) return false;

            _context.WishlistItems.Remove(item);
            await _context.SaveChangesAsync();
            return true;
        }
    }
}