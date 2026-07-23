using Microsoft.AspNetCore.Identity;
//test
namespace RentalSys.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string? FirstName { get; set; }
        public string? LastName { get; set; }
        public string? PhoneNumber { get; set; }  // Override default
        public string? ProfilePhoto { get; set; }
        public DateTime? DateOfBirth { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public bool IsBlocked { get; set; } = false;

        // User role: Admin, Owner, Tenant (for easy access)
        public string? UserType { get; set; }
    }
}