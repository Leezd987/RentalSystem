using Microsoft.AspNetCore.Identity;
using RentalSys.Models.Entities;

namespace RentalSys.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? PhoneNumber { get; set; }
        public string? ProfilePhoto { get; set; }
        public DateTime? DateOfBirth { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;   // fixed: UtcNow
        public bool IsBlocked { get; set; } = false;

        // User role: Admin, Owner, Tenant
        public string? UserType { get; set; }

        // ADD THIS — replaces the custom User.Properties navigation
        public List<Property> Properties { get; set; } = new List<Property>();
    }
}