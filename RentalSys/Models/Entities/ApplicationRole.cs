using System.ComponentModel.DataAnnotations;

namespace RentalSys.Models.Entities
{
    public class ApplicationRole
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(50)]
        public string Name { get; set; } = string.Empty;

        [StringLength(200)]
        public string? Description { get; set; }
    }
}
