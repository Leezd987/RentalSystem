using RentalSys.Models.Entities;

namespace RentalSys.Services
{
    public class PropertyCardDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public decimal Price { get; set; }
        public string Address { get; set; } = string.Empty;
        public string? Latitude { get; set; }
        public string? Longitude { get; set; }
        public string? CategoryName { get; set; }
        public string? PrimaryPhoto { get; set; }
        public double AverageRating { get; set; }
        public int ReviewsCount { get; set; }
        public int AvailableUnits { get; set; }
        public int TotalUnits { get; set; }
        public bool IsFeatured { get; set; }
        public string Status { get; set; } = string.Empty;
    }

    public interface ICatalogService
    {
        Task<(List<PropertyCardDto> Items, int TotalCount)> SearchAsync(
            string? search, int? categoryId, decimal? minPrice, decimal? maxPrice,
            string? location, string? sortBy, int page, int pageSize);
        Task<Property?> GetByIdAsync(int id);
        Task<List<PropertyCardDto>> GetTopRatedAsync(int count);
        Task<List<PropertyCardDto>> GetFeaturedAsync(int count);
        Task<List<PropertyCardDto>> GetByIdsAsync(List<int> ids);
        Task<List<Review>> GetReviewsAsync(int propertyId);
        Task<(bool Success, string? ErrorMessage)> AddReviewAsync(int propertyId, string userId, int rating, string? comment);
        Task<bool> HasReviewedAsync(int propertyId, string userId);
    }
}