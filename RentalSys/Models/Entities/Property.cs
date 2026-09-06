using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using RentalSys.Models;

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

        [Required]
        public string Title { get; set; } = string.Empty;

        [Required]
        public string Description { get; set; } = string.Empty;

        [Required]
        public decimal Price { get; set; }

        [Required]
        public string Address { get; set; } = string.Empty;

        public string? Latitude { get; set; }
        public string? Longitude { get; set; }

        public int? AreaSize { get; set; }
        public int? Bedrooms { get; set; }
        public int? Bathrooms { get; set; }

        public int CategoryId { get; set; }

        [ForeignKey("CategoryId")]
        public Category? Category { get; set; } = null!;

        public string? OwnerId { get; set; }

        [ForeignKey("OwnerId")]
        public ApplicationUser? Owner { get; set; }

        public int TotalUnits { get; set; } = 1;
        public int AvailableUnits { get; set; } = 1;

        public PropertyStatus Status { get; set; } = PropertyStatus.Available;
        public bool IsFeatured { get; set; } = false;
        public int ViewCount { get; set; } = 0;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

        public List<PropertyPhoto> Photos { get; set; } = new List<PropertyPhoto>();
        public string? VideoUrl { get; set; }
        public List<Review> Reviews { get; set; } = new List<Review>();

        public ValidationResult ValidateAvailableUnits()
        {
            if (AvailableUnits > TotalUnits)
            {
                return new ValidationResult("Available Units cannot be greater than Total Units.");
            }
            return ValidationResult.Success;
        }
    }
}