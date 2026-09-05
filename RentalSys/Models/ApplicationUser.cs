using System.ComponentModel.DataAnnotations;
using RentalSys.Models.Entities;

namespace RentalSys.Models
{
    public class ApplicationUser
    {
        [Key]
        [StringLength(450)]
        public string Id { get; set; } = Guid.NewGuid().ToString();

        [Required]
        [StringLength(100)]
        public string UserName { get; set; } = string.Empty;

        [Required]
        [StringLength(200)]
        public string Email { get; set; } = string.Empty;

        public string? PasswordHash { get; set; }

        public string? FirstName { get; set; }
        public string? LastName { get; set; }

        [StringLength(20)]
        public string? PhoneNumber { get; set; }

        public string? ProfilePhoto { get; set; }
        public DateTime? DateOfBirth { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public bool IsBlocked { get; set; } = false;
        public bool EmailConfirmed { get; set; } = false;

        public string? UserType { get; set; }

        public List<Property> Properties { get; set; } = new List<Property>();
        public List<ApplicationUserRole> UserRoles { get; set; } = new List<ApplicationUserRole>();
        public List<WishlistItem> WishlistItems { get; set; } = new List<WishlistItem>();
    }
}
