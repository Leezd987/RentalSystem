using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RentalSys.Models.Entities
{
    public enum PropertyStatus
    {
        Available,
        Rented,
        Maintenance,
        Reserved
    }

    public class Property
    {
        [Key]
        public int Id { get; set; }

        [Required(ErrorMessage = "Property title is required")]
        [StringLength(200, ErrorMessage = "Title cannot exceed 200 characters")]
        public string Title { get; set; } = string.Empty;

        [Required(ErrorMessage = "Description is required")]
        public string Description { get; set; } = string.Empty;

        [Required(ErrorMessage = "Price is required")]
        [DataType(DataType.Currency)]
        [Range(0, 9999999.99, ErrorMessage = "Price must be between 0 and 9,999,999.99")]
        public decimal Price { get; set; }

        [Required(ErrorMessage = "Address is required")]
        [StringLength(200)]
        public string Address { get; set; } = string.Empty;

        public string? Latitude { get; set; }
        public string? Longitude { get; set; }

        [Range(0, 10000)]
        public int? AreaSize { get; set; }

        [Range(0, 20)]
        public int? Bedrooms { get; set; }

        [Range(0, 20)]
        public int? Bathrooms { get; set; }

        [Required]
        public int CategoryId { get; set; }

        [ForeignKey("CategoryId")]
        public Category Category { get; set; } = new Category();

        public string? OwnerId { get; set; }   // ? CHANGED: Made optional

        [Range(0, 9999)]
        public int TotalUnits { get; set; } = 1;

        [Range(0, 9999)]
        public int AvailableUnits { get; set; } = 1;

        public PropertyStatus Status { get; set; } = PropertyStatus.Available;
        public bool IsFeatured { get; set; } = false;
        public int ViewCount { get; set; } = 0;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public List<PropertyPhoto> Photos { get; set; } = new List<PropertyPhoto>();
    }
}