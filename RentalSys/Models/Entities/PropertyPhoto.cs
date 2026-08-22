using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RentalSys.Models.Entities
{
    public class PropertyPhoto
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int PropertyId { get; set; }

        [ForeignKey("PropertyId")]
        public Property Property { get; set; } = new Property();  // ✅ Initialized

        [Required]
        public string ImageUrl { get; set; } = string.Empty;  // ✅ Added default value

        public string? ThumbnailUrl { get; set; }  // ✅ Made nullable

        public bool IsPrimary { get; set; } = false;
        public int DisplayOrder { get; set; } = 0;

        public DateTime UploadedAt { get; set; } = DateTime.Now;
    }
}