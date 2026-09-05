using Microsoft.EntityFrameworkCore;
using RentalSys.Data;
using RentalSys.Models.Entities;

namespace RentalSys.Services
{
    public class CatalogService : ICatalogService
    {
        private readonly ApplicationDbContext _context;

        public CatalogService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<(List<PropertyCardDto> Items, int TotalCount)> SearchAsync(
            string? search, int? categoryId, decimal? minPrice, decimal? maxPrice,
            string? location, string? sortBy, int page, int pageSize)
        {
            var query = _context.Properties
                .Include(p => p.Category)
                .Include(p => p.Photos)
                .Include(p => p.Reviews)
                .Where(p => p.Status != Models.Entities.PropertyStatus.Maintenance)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.ToLower();
                query = query.Where(p => p.Title.ToLower().Contains(term) ||
                                        p.Description != null && p.Description.ToLower().Contains(term));
            }

            if (categoryId.HasValue)
            {
                query = query.Where(p => p.CategoryId == categoryId.Value);
            }

            if (minPrice.HasValue)
            {
                query = query.Where(p => p.Price >= minPrice.Value);
            }

            if (maxPrice.HasValue)
            {
                query = query.Where(p => p.Price <= maxPrice.Value);
            }

            if (!string.IsNullOrWhiteSpace(location))
            {
                var loc = location.ToLower();
                query = query.Where(p => p.Address.ToLower().Contains(loc));
            }

            var totalCount = await query.CountAsync();

            query = sortBy?.ToLower() switch
            {
                "price" => query.OrderBy(p => p.Price),
                "price_desc" => query.OrderByDescending(p => p.Price),
                "rating" => query.OrderBy(p => p.Reviews.Average(r => r.Rating)),
                "rating_desc" => query.OrderByDescending(p => p.Reviews.Average(r => r.Rating)),
                "name" => query.OrderBy(p => p.Title),
                "name_desc" => query.OrderByDescending(p => p.Title),
                "newest" => query.OrderByDescending(p => p.CreatedAt),
                _ => query.OrderByDescending(p => p.IsFeatured).ThenByDescending(p => p.CreatedAt)
            };

            var items = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items.Select(ToCardDto).ToList(), totalCount);
        }

        public async Task<Property?> GetByIdAsync(int id)
        {
            return await _context.Properties
                .Include(p => p.Category)
                .Include(p => p.Photos)
                .Include(p => p.Reviews)
                    .ThenInclude(r => r.User)
                .FirstOrDefaultAsync(p => p.Id == id);
        }

        public async Task<List<PropertyCardDto>> GetTopRatedAsync(int count)
        {
            var items = await _context.Properties
                .Include(p => p.Category)
                .Include(p => p.Photos)
                .Include(p => p.Reviews)
                .Where(p => p.Status != Models.Entities.PropertyStatus.Maintenance && p.Reviews.Any())
                .OrderByDescending(p => p.Reviews.Average(r => r.Rating))
                .Take(count)
                .ToListAsync();

            return items.Select(ToCardDto).ToList();
        }

        public async Task<List<PropertyCardDto>> GetFeaturedAsync(int count)
        {
            var items = await _context.Properties
                .Include(p => p.Category)
                .Include(p => p.Photos)
                .Include(p => p.Reviews)
                .Where(p => p.IsFeatured && p.Status != Models.Entities.PropertyStatus.Maintenance)
                .OrderByDescending(p => p.CreatedAt)
                .Take(count)
                .ToListAsync();

            return items.Select(ToCardDto).ToList();
        }

        public async Task<List<PropertyCardDto>> GetByIdsAsync(List<int> ids)
        {
            if (ids == null || ids.Count == 0) return new List<PropertyCardDto>();

            var items = await _context.Properties
                .Include(p => p.Category)
                .Include(p => p.Photos)
                .Include(p => p.Reviews)
                .Where(p => ids.Contains(p.Id) && p.Status != Models.Entities.PropertyStatus.Maintenance)
                .ToListAsync();

            return items.Select(ToCardDto).ToList();
        }

        public async Task<List<Review>> GetReviewsAsync(int propertyId)
        {
            return await _context.Reviews
                .Include(r => r.User)
                .Where(r => r.PropertyId == propertyId)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();
        }

        public async Task<(bool Success, string? ErrorMessage)> AddReviewAsync(int propertyId, string userId, int rating, string? comment)
        {
            if (rating < 1 || rating > 5)
            {
                return (false, "Rating must be between 1 and 5.");
            }

            var propertyExists = await _context.Properties.AnyAsync(p => p.Id == propertyId);
            if (!propertyExists)
            {
                return (false, "Property not found.");
            }

            var existing = await _context.Reviews
                .FirstOrDefaultAsync(r => r.PropertyId == propertyId && r.UserId == userId);

            if (existing != null)
            {
                existing.Rating = rating;
                existing.Comment = string.IsNullOrWhiteSpace(comment) ? existing.Comment : comment;
                existing.CreatedAt = DateTime.UtcNow;
            }
            else
            {
                _context.Reviews.Add(new Review
                {
                    PropertyId = propertyId,
                    UserId = userId,
                    Rating = rating,
                    Comment = comment,
                    CreatedAt = DateTime.UtcNow
                });
            }

            await _context.SaveChangesAsync();
            return (true, null);
        }

        public async Task<bool> HasReviewedAsync(int propertyId, string userId)
        {
            return await _context.Reviews.AnyAsync(r => r.PropertyId == propertyId && r.UserId == userId);
        }

        private static PropertyCardDto ToCardDto(Property p)
        {
            var primary = p.Photos
                .OrderByDescending(ph => ph.IsPrimary)
                .ThenBy(ph => ph.DisplayOrder)
                .FirstOrDefault();

            return new PropertyCardDto
            {
                Id = p.Id,
                Title = p.Title,
                Description = p.Description,
                Price = p.Price,
                Address = p.Address,
                Latitude = p.Latitude,
                Longitude = p.Longitude,
                CategoryName = p.Category?.Name,
                PrimaryPhoto = primary?.ImageUrl,
                AverageRating = p.Reviews.Count > 0 ? p.Reviews.Average(r => r.Rating) : 0,
                ReviewsCount = p.Reviews.Count,
                AvailableUnits = p.AvailableUnits,
                TotalUnits = p.TotalUnits,
                IsFeatured = p.IsFeatured,
                Status = p.Status.ToString()
            };
        }
    }
}