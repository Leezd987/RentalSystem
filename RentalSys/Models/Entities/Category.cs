using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RentalSys.Models.Entities
{
    public class Category
    {
        [Key]
        public int Id { get; set; }

        [Required(ErrorMessage = "Category name is required")]
        [StringLength(100, ErrorMessage = "Category name cannot exceed 100 characters")]
        public string Name { get; set; } = string.Empty;  // ✅ Added default value

        [StringLength(500)]
        public string Description { get; set; } = string.Empty;  // ✅ Added default value

        public string? IconImageUrl { get; set; }  // ✅ Made nullable

        // Self-referencing for Sub-Categories
        public int? ParentCategoryId { get; set; }

        [ForeignKey("ParentCategoryId")]
        public Category? ParentCategory { get; set; }  // ✅ Made nullable
        public List<Category> SubCategories { get; set; } = new List<Category>();  // ✅ Initialized

        public int DisplayOrder { get; set; } = 0;
        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        // Navigation property to Properties
        public List<Property> Properties { get; set; } = new List<Property>();  // ✅ Initialized
    }
}