using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RentalSys.Data;
using RentalSys.Models;
using RentalSys.Models.Entities;
using RentalSys.Services;
using QuestPDF.Infrastructure;

namespace RentalSys
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
                ?? throw new InvalidOperationException("Connection string 'DefaultConnection' not found.");

            builder.Services.AddDbContext<ApplicationDbContext>(options =>
                options.UseSqlServer(connectionString));

            builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
                .AddCookie(options =>
                {
                    options.LoginPath = "/Account/Login";
                    options.LogoutPath = "/Account/Logout";
                    options.AccessDeniedPath = "/Account/AccessDenied";
                    options.ExpireTimeSpan = TimeSpan.FromHours(8);
                    options.SlidingExpiration = true;
                    options.Cookie.HttpOnly = true;
                    options.Cookie.SameSite = SameSiteMode.Lax;
                    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;

                    options.Events.OnValidatePrincipal = async context =>
                    {
                        var userId = context.Principal?.FindFirstValue(ClaimTypes.NameIdentifier);
                        if (string.IsNullOrEmpty(userId))
                        {
                            context.RejectPrincipal();
                            return;
                        }

                        var db = context.HttpContext.RequestServices
                            .GetRequiredService<ApplicationDbContext>();
                        var exists = await db.Users.AsNoTracking()
                            .AnyAsync(u => u.Id == userId);
                        if (!exists)
                            context.RejectPrincipal();
                    };
                });

            builder.Services.AddControllersWithViews();
            builder.Services.AddHttpClient();

            builder.Services.AddHttpContextAccessor();
            builder.Services.AddSession(options =>
            {
                options.IdleTimeout = TimeSpan.FromHours(8);
                options.Cookie.HttpOnly = true;
            });

            builder.Services.AddScoped<IAuthService, AuthService>();
            builder.Services.AddScoped<IUserService, UserService>();
            builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();
            builder.Services.AddScoped<IOrderService, OrderService>();
            builder.Services.AddScoped<IStripePaymentService, StripePaymentService>();
            builder.Services.AddScoped<IEmailService, EmailService>();
            builder.Services.AddScoped<ISmsService, SmsService>();
            builder.Services.AddScoped<ICaptchaService, HCaptchaService>();
            builder.Services.AddScoped<IAuditService, AuditService>();
            builder.Services.AddScoped<IReceiptPdfService, ReceiptPdfService>();
            builder.Services.AddScoped<ICatalogService, CatalogService>();
            builder.Services.AddScoped<ICartService, CartService>();
            builder.Services.AddScoped<IWishlistService, WishlistService>();

            QuestPDF.Settings.License = LicenseType.Community;

            var app = builder.Build();

            app.Use(async (context, next) =>
            {
                context.Response.Headers["X-Content-Type-Options"] = "nosniff";
                context.Response.Headers["X-Frame-Options"] = "DENY";
                context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
                context.Response.Headers["X-XSS-Protection"] = "1; mode=block";
                context.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

                if (app.Environment.IsDevelopment())
                {
                    context.Response.Headers["Content-Security-Policy"] =
                        "default-src 'self';" +
                        "script-src 'self' 'unsafe-inline' https://code.jquery.com https://js.hcaptcha.com https://js.stripe.com https://cdn.jsdelivr.net;" +
                        "style-src 'self' 'unsafe-inline' https://code.jquery.com https://cdn.jsdelivr.net;" +
                        "font-src 'self' https://cdn.jsdelivr.net;" +
                        "img-src 'self' data: blob: https://*.hcaptcha.com;" +
                        "frame-src https://*.hcaptcha.com https://newassets.hcaptcha.com https://js.stripe.com https://hooks.stripe.com;" +
                        "connect-src 'self' http://localhost:* ws://localhost:* https://*.hcaptcha.com https://api.stripe.com;" +
                        "object-src 'none';" +
                        "base-uri 'self';" +
                        "frame-ancestors 'none';" +
                        "form-action 'self'";
                }
                else
                {
                    context.Response.Headers["Content-Security-Policy"] =
                        "default-src 'self';" +
                        "script-src 'self' 'unsafe-inline' https://code.jquery.com https://js.hcaptcha.com https://js.stripe.com https://cdn.jsdelivr.net;" +
                        "style-src 'self' 'unsafe-inline' https://code.jquery.com https://cdn.jsdelivr.net;" +
                        "font-src 'self' https://cdn.jsdelivr.net;" +
                        "img-src 'self' data: blob: https://*.hcaptcha.com;" +
                        "frame-src https://*.hcaptcha.com https://newassets.hcaptcha.com https://js.stripe.com https://hooks.stripe.com;" +
                        "connect-src 'self' https://*.hcaptcha.com https://api.stripe.com;" +
                        "object-src 'none';" +
                        "base-uri 'self';" +
                        "frame-ancestors 'none';" +
                        "form-action 'self'";
                }

                await next();
            });

            using (var scope = app.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                db.Database.Migrate();
                await SeedData.InitializeAsync(scope.ServiceProvider);
            }

            if (app.Environment.IsDevelopment())
            {
                app.UseMigrationsEndPoint();
            }
            else
            {
                app.UseExceptionHandler("/Home/Error");
                app.UseHsts();
            }

            app.UseRouting();

            app.UseAuthentication();
            app.UseAuthorization();

            app.UseSession();

            app.MapStaticAssets();
            app.MapControllerRoute(
                name: "default",
                pattern: "{controller=Home}/{action=Index}/{id?}")
                .WithStaticAssets();

            app.Run();
        }
    }

    public static class SeedData
    {
        public static async Task InitializeAsync(IServiceProvider serviceProvider)
        {
            using var context = new ApplicationDbContext(
                serviceProvider.GetRequiredService<DbContextOptions<ApplicationDbContext>>());

            var passwordHasher = new PasswordHasher<ApplicationUser>();

            // Seed roles
            var roles = new[] { "Admin", "Owner", "Tenant" };
            foreach (var roleName in roles)
            {
                if (!context.Roles.Any(r => r.Name == roleName))
                {
                    context.Roles.Add(new ApplicationRole
                    {
                        Name = roleName,
                        Description = $"{roleName} role"
                    });
                }
            }
            await context.SaveChangesAsync();

            // Seed admin account
            if (!context.Users.Any(u => u.Email == "admin@rentalsys.com"))
            {
                var admin = new ApplicationUser
                {
                    Id = Guid.NewGuid().ToString(),
                    UserName = "admin",
                    Email = "admin@rentalsys.com",
                    FirstName = "System",
                    LastName = "Administrator",
                    UserType = "Admin",
                    EmailConfirmed = true,
                    CreatedAt = DateTime.UtcNow
                };
                admin.PasswordHash = passwordHasher.HashPassword(admin, "Admin@123");
                context.Users.Add(admin);
                await context.SaveChangesAsync();

                var adminRole = context.Roles.FirstOrDefault(r => r.Name == "Admin");
                if (adminRole != null)
                {
                    context.UserRoles.Add(new ApplicationUserRole
                    {
                        UserId = admin.Id,
                        RoleId = adminRole.Id
                    });
                    await context.SaveChangesAsync();
                }
            }
            // Seed test admin account (no verification required)
            if (!context.Users.Any(u => u.Email == "testadmin@rentalsys.com"))
            {
                var testAdmin = new ApplicationUser
                {
                    Id = Guid.NewGuid().ToString(),
                    UserName = "testadmin",
                    Email = "testadmin@rentalsys.com",
                    FirstName = "Test",
                    LastName = "Admin",
                    UserType = "Admin",
                    EmailConfirmed = true,
                    CreatedAt = DateTime.UtcNow
                };
                testAdmin.PasswordHash = passwordHasher.HashPassword(testAdmin, "TestAdmin@123");
                context.Users.Add(testAdmin);
                await context.SaveChangesAsync();

                var adminRole = context.Roles.FirstOrDefault(r => r.Name == "Admin");
                if (adminRole != null)
                {
                    context.UserRoles.Add(new ApplicationUserRole
                    {
                        UserId = testAdmin.Id,
                        RoleId = adminRole.Id
                    });
                    await context.SaveChangesAsync();
                }
            }
        }
    }
}
