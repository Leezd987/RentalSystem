using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using RentalSys.Models;


namespace RentalSys.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>  // Changed!
    {
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }
    }
}