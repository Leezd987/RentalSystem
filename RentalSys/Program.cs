using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RentalSys.Data;
using RentalSys.Models;
using RentalSys.Models.Entities;
using RentalSys.Services;
using QuestPDF.Infrastructure;
using System.Globalization;

namespace RentalSys
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Display all money values as RM instead of the server's default $ (Malaysia locale).
            // Applies process-wide to every .ToString("C") call, including any your teammates use for Cart/Catalog prices.
            var currencyCulture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
            currencyCulture.NumberFormat.CurrencySymbol = "RM ";
            CultureInfo.DefaultThreadCurrentCulture = currencyCulture;
            CultureInfo.DefaultThreadCurrentUICulture = currencyCulture;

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
        private static readonly IReadOnlyList<string> DemoRoles = new[] { "Admin", "Owner", "Tenant" };

        // Fixed credentials so the demo accounts are guaranteed to exist and be testable.
        public const string DemoOwnerEmail = "owner@rentalsys.com";
        public const string DemoOwnerPassword = "Owner@123";
        public const string DemoTenantEmail = "tenant@rentalsys.com";
        public const string DemoTenantPassword = "Tenant@123";

        public static async Task InitializeAsync(IServiceProvider serviceProvider)
        {
            using var context = new ApplicationDbContext(
                serviceProvider.GetRequiredService<DbContextOptions<ApplicationDbContext>>());

            var passwordHasher = new PasswordHasher<ApplicationUser>();
            var now = DateTime.Now;

            // ---- Roles ----
            foreach (var roleName in DemoRoles)
            {
                if (!await context.Roles.AnyAsync(r => r.Name == roleName))
                {
                    context.Roles.Add(new ApplicationRole
                    {
                        Name = roleName,
                        Description = $"{roleName} role"
                    });
                }
            }
            await context.SaveChangesAsync();

            var ownerRole = await context.Roles.FirstAsync(r => r.Name == "Owner");
            var tenantRole = await context.Roles.FirstAsync(r => r.Name == "Tenant");
            var adminRole = await context.Roles.FirstAsync(r => r.Name == "Admin");

            // ---- Users ----
            // System admins
            var admin = await EnsureUserAsync(context, passwordHasher, "admin", "admin@rentalsys.com", "Admin@123",
                "System", "Administrator", "Admin", null);
            await EnsureUserRoleAsync(context, admin, adminRole);
            var testAdmin = await EnsureUserAsync(context, passwordHasher, "testadmin", "testadmin@rentalsys.com", "TestAdmin@123",
                "Test", "Admin", "Admin", null);
            await EnsureUserRoleAsync(context, testAdmin, adminRole);

            // Demo owner + tenants (all confirmed so login is unblocked and email not required)
            var owner = await EnsureUserAsync(context, passwordHasher, "owner", DemoOwnerEmail, DemoOwnerPassword,
                "Aiman", "Rahim", "Owner", "Owner");
            var tenant1 = await EnsureUserAsync(context, passwordHasher, "tenant", DemoTenantEmail, DemoTenantPassword,
                "Nurul", "Aziz", "Tenant", "Tenant");
            var tenant2 = await EnsureUserAsync(context, passwordHasher, "tenant2", "tenant2@rentalsys.com", DemoTenantPassword,
                "Wei", "Lim", "Tenant", "Tenant");
            var tenant3 = await EnsureUserAsync(context, passwordHasher, "tenant3", "tenant3@rentalsys.com", DemoTenantPassword,
                "Priya", "Nair", "Tenant", "Tenant");

            // Link owner/tenants to their roles
            await EnsureUserRoleAsync(context, owner, ownerRole);
            await EnsureUserRoleAsync(context, tenant1, tenantRole);
            await EnsureUserRoleAsync(context, tenant2, tenantRole);
            await EnsureUserRoleAsync(context, tenant3, tenantRole);

            // ---- Categories ----
            var catApartment = await EnsureCategoryAsync(context, "Apartment",
                "Modern apartments with full amenities for short and long stays.", 1, "bi-building");
            var catVilla = await EnsureCategoryAsync(context, "Villa",
                "Private villas with pools and exclusive space for a lavish stay.", 2, "bi-house-heart");
            var catHomestay = await EnsureCategoryAsync(context, "Homestay",
                "Cozy, home-like stays hosted by locals.", 3, "bi-house-door");
            var catResort = await EnsureCategoryAsync(context, "Resort",
                "Full-service resort accommodation surrounded by nature.", 4, "bi-tree");

            // ---- Samples properties (seeded once per title, coexisting with any existing data) ----
            var properties = new[]
                {
                    new Property
                    {
                        Title = "Skyline Executive Tower Apartment",
                        Description = "A stunning corner unit on the 25th floor with panoramic city views. " +
                            "Includes a fully equipped kitchen, high-speed Wi-Fi, gym access and secure parking. " +
                            "Minutes from the financial district and shopping malls.",
                        Price = 320m, Address = "Jalan Ampang, Kuala Lumpur",
                        Latitude = "3.1582", Longitude = "101.7305",
                        AreaSize = 980, Bedrooms = 2, Bathrooms = 2,
                        Category = catApartment, OwnerId = owner.Id,
                        TotalUnits = 3, AvailableUnits = 2, Status = PropertyStatus.Available,
                        IsFeatured = true, ViewCount = 540, CreatedAt = now, UpdatedAt = now,
                        VideoUrl = "https://www.youtube.com/embed/ScMzIvxBSi4"
                    },
                    new Property
                    {
                        Title = "Sea Breeze Beachfront Villa",
                        Description = "Beachfront villa with a private infinity pool, open-air pavilion and direct " +
                            "access to a pristine white-sand beach. Ideal for families and couples celebrating " +
                            "a special occasion. Full-time housekeeping included.",
                        Price = 850m, Address = "Pantai Cenang, Langkawi",
                        Latitude = "6.2968", Longitude = "99.7275",
                        AreaSize = 2200, Bedrooms = 4, Bathrooms = 5,
                        Category = catVilla, OwnerId = owner.Id,
                        TotalUnits = 1, AvailableUnits = 1, Status = PropertyStatus.Available,
                        IsFeatured = true, ViewCount = 1280, CreatedAt = now, UpdatedAt = now,
                        VideoUrl = "https://www.youtube.com/embed/a7uGqZmBQDs"
                    },
                    new Property
                    {
                        Title = "Hillside Garden Homestay",
                        Description = "A tranquil homestay nestled in the Cameron Highlands, surrounded by tea " +
                            "plantations and cool mountain air. Warm Malaysian hospitality, home-cooked meals " +
                            "and a guided tour of the local farms included.",
                        Price = 210m, Address = "Brinchang, Cameron Highlands",
                        Latitude = "4.4764", Longitude = "101.3846",
                        AreaSize = 750, Bedrooms = 2, Bathrooms = 1,
                        Category = catHomestay, OwnerId = owner.Id,
                        TotalUnits = 2, AvailableUnits = 2, Status = PropertyStatus.Available,
                        IsFeatured = false, ViewCount = 310, CreatedAt = now, UpdatedAt = now
                    },
                    new Property
                    {
                        Title = "Rainforest Canopy Resort Cabin",
                        Description = "Eco-luxury cabin suspended among rainforest canopies overlooking the " +
                            "Sungai Sedim river. Breakfast at the treetop restaurant, guided night walks and " +
                            "a zip-line pass are included with the stay.",
                        Price = 480m, Address = "Kulim, Kedah",
                        Latitude = "5.2842", Longitude = "100.8932",
                        AreaSize = 620, Bedrooms = 1, Bathrooms = 1,
                        Category = catResort, OwnerId = owner.Id,
                        TotalUnits = 4, AvailableUnits = 3, Status = PropertyStatus.Available,
                        IsFeatured = true, ViewCount = 760, CreatedAt = now, UpdatedAt = now
                    },
                    new Property
                    {
                        Title = "Heritage Colonial Guesthouse",
                        Description = "A lovingly restored heritage guesthouse in the heart of George Town, " +
                            "UNESCO World Heritage Site. Traditional furnishings, courtyard breakfast and " +
                            "evening street-food walking tours arranged on request.",
                        Price = 175m, Address = "Lebuh Armenian, George Town, Penang",
                        Latitude = "5.4141", Longitude = "100.3358",
                        AreaSize = 500, Bedrooms = 1, Bathrooms = 1,
                        Category = catHomestay, OwnerId = owner.Id,
                        TotalUnits = 5, AvailableUnits = 4, Status = PropertyStatus.Available,
                        IsFeatured = false, ViewCount = 220, CreatedAt = now, UpdatedAt = now
                    },
                    new Property
                    {
                        Title = "Marina Bay Luxury Condo",
                        Description = "Premium condo overlooking the marina with harbour views and a rooftop " +
                            "pool. Sky lounge, gym and concierge service. Walking distance to fine dining " +
                            "and the promenade.",
                        Price = 560m, Address = "Tanjung, Kota Kinabalu",
                        Latitude = "5.9642", Longitude = "116.0730",
                        AreaSize = 1100, Bedrooms = 3, Bathrooms = 3,
                        Category = catApartment, OwnerId = owner.Id,
                        TotalUnits = 2, AvailableUnits = 1, Status = PropertyStatus.Available,
                        IsFeatured = true, ViewCount = 515, CreatedAt = now, UpdatedAt = now
                    },
                    new Property
                    {
                        Title = "Orchard Retreat Private Pool Villa",
                        Description = "Private villa surrounded by an orchard of tropical fruit trees, featuring " +
                            "a saltwater pool, outdoor jacuzzi and a staffed kitchen. A serene escape just 20 " +
                            "minutes from the city centre.",
                        Price = 640m, Address = "Ulu Tiram, Johor Bahru",
                        Latitude = "1.6004", Longitude = "103.8170",
                        AreaSize = 1900, Bedrooms = 3, Bathrooms = 3,
                        Category = catVilla, OwnerId = owner.Id,
                        TotalUnits = 1, AvailableUnits = 1, Status = PropertyStatus.Available,
                        IsFeatured = false, ViewCount = 340, CreatedAt = now, UpdatedAt = now
                    }
                };

                var addedProperties = new List<Property>();
                foreach (var p in properties)
                {
                    if (!await context.Properties.AnyAsync(x => x.Title == p.Title))
                    {
                        context.Properties.Add(p);
                        addedProperties.Add(p);
                    }
                }
                await context.SaveChangesAsync();

                foreach (var p in addedProperties)
                {
                    AddPhoto(context, p.Id, $"https://picsum.photos/seed/{p.Id}a/900/600", true, 1);
                    AddPhoto(context, p.Id, $"https://picsum.photos/seed/{p.Id}b/900/600", false, 2);
                    AddPhoto(context, p.Id, $"https://picsum.photos/seed/{p.Id}c/900/600", false, 3);
                }
                await context.SaveChangesAsync();

                var seededPropIds = await context.Properties
                    .Where(p => properties.Select(s => s.Title).Contains(p.Title))
                    .ToDictionaryAsync(p => p.Title, p => p.Id);

                // Reviews from the demo tenants to drive average ratings.
                var reviews = new[]
                {
                    new Review { PropertyId = seededPropIds["Skyline Executive Tower Apartment"], UserId = tenant1.Id, Rating = 5, Comment = "Amazing views and a spotless apartment. The location was perfect for our business trip.", CreatedAt = now.AddDays(-12) },
                    new Review { PropertyId = seededPropIds["Skyline Executive Tower Apartment"], UserId = tenant2.Id, Rating = 4, Comment = "Great place, very comfortable. Parking was a little tight but everything else was excellent.", CreatedAt = now.AddDays(-5) },
                    new Review { PropertyId = seededPropIds["Sea Breeze Beachfront Villa"], UserId = tenant3.Id, Rating = 5, Comment = "The beachfront villa exceeded our expectations. The private pool was the highlight of our honeymoon!", CreatedAt = now.AddDays(-20) },
                    new Review { PropertyId = seededPropIds["Sea Breeze Beachfront Villa"], UserId = tenant1.Id, Rating = 5, Comment = "Pure luxury. Housekeeping was superb and the sunset views were unforgettable.", CreatedAt = now.AddDays(-3) },
                    new Review { PropertyId = seededPropIds["Hillside Garden Homestay"], UserId = tenant2.Id, Rating = 4, Comment = "Lovely homestay with genuinely warm hosts. Breakfast was delicious!", CreatedAt = now.AddDays(-8) },
                    new Review { PropertyId = seededPropIds["Rainforest Canopy Resort Cabin"], UserId = tenant3.Id, Rating = 5, Comment = "Waking up in the canopy was magical. The night jungle walk was a great touch.", CreatedAt = now.AddDays(-15) },
                    new Review { PropertyId = seededPropIds["Rainforest Canopy Resort Cabin"], UserId = tenant1.Id, Rating = 4, Comment = "Beautiful cabin and attentive staff. A little remote but worth the drive.", CreatedAt = now.AddDays(-4) },
                    new Review { PropertyId = seededPropIds["Marina Bay Luxury Condo"], UserId = tenant2.Id, Rating = 5, Comment = "Perfect condo with breathtaking marina views. Highly recommended.", CreatedAt = now.AddDays(-9) }
                };

                foreach (var r in reviews)
                {
                    if (!context.Reviews.Any(x => x.UserId == r.UserId && x.PropertyId == r.PropertyId))
                    {
                        context.Reviews.Add(r);
                    }
                }
                await context.SaveChangesAsync();

                // Recent completed bookings so the demo history + sales charts have data.
                // A Completed/past order does not reduce current stock or block future dates.
                var completedOrders = new[]
                {
                    (Tenant: tenant1, PropId: seededPropIds["Skyline Executive Tower Apartment"], Start: now.AddDays(-30), End: now.AddDays(-26), Units: 1, Status: OrderStatus.Completed),
                    (Tenant: tenant3, PropId: seededPropIds["Sea Breeze Beachfront Villa"], Start: now.AddDays(-21), End: now.AddDays(-18), Units: 1, Status: OrderStatus.Completed),
                    (Tenant: tenant2, PropId: seededPropIds["Rainforest Canopy Resort Cabin"], Start: now.AddDays(-12), End: now.AddDays(-9), Units: 2, Status: OrderStatus.Completed)
                };

                foreach (var (tenant, propertyId, start, end, units, status) in completedOrders)
                {
                    var orderNumber = $"ORD-DEMO-{propertyId}{units}";
                    if (await context.Orders.AnyAsync(o => o.OrderNumber == orderNumber)) continue;

                    var property = await context.Properties.FirstAsync(p => p.Id == propertyId);
                    var address = await EnsureAddressAsync(context, tenant,
                        $"{tenant.FirstName} {tenant.LastName}", "012-3456789",
                        "12 Jalan Temporary", null, "Kuala Lumpur", "Wilayah Persekutuan", "50000", "Malaysia");
                    var days = Math.Max(1, (end.Date - start.Date).Days);
                    var subTotal = property.Price * units * days;
                    var taxRatePercent = 6m;
                    var taxAmount = Math.Round(subTotal * 0.06m, 2);

                    var order = new Order
                    {
                        OrderNumber = orderNumber,
                        TenantId = tenant.Id,
                        PropertyId = property.Id,
                        ShippingAddressId = address.Id,
                        StartDate = start.Date,
                        EndDate = end.Date,
                        Units = units,
                        UnitPrice = property.Price,
                        SubTotal = subTotal,
                        TaxRate = taxRatePercent,
                        TaxAmount = taxAmount,
                        TotalAmount = subTotal + taxAmount,
                        Status = status,
                        PaymentStatus = OrderPaymentStatus.Paid,
                        Notes = "Seeded demo booking.",
                        CreatedAt = start,
                        UpdatedAt = end.AddDays(2),
                        CancelledAt = null
                    };
                    context.Orders.Add(order);
                    await context.SaveChangesAsync();

                    context.OrderStatusHistories.Add(new OrderStatusHistory
                    {
                        OrderId = order.Id,
                        OldStatus = OrderStatus.Pending,
                        NewStatus = OrderStatus.Confirmed,
                        ChangedByUserId = tenant.Id,
                        Notes = "Seeded demo booking (confirmed + paid).",
                        ChangedAt = start
                    });
                    context.Payments.Add(new Payment
                    {
                        OrderId = order.Id,
                        Amount = order.TotalAmount,
                        Currency = "usd",
                        PaymentMethod = "card",
                        Status = PaymentTransactionStatus.Succeeded,
                        CreatedAt = start,
                        PaidAt = start
                    });
                }
                await context.SaveChangesAsync();

                // Owner has already blocked a future weekend on one property to demo the
                // "blocked period" availability message.
                await EnsureBlockedDatesAsync(context, seededPropIds["Rainforest Canopy Resort Cabin"], now.AddDays(20), now.AddDays(22));
        }

        private static async Task<ApplicationUser> EnsureUserAsync(ApplicationDbContext context,
            PasswordHasher<ApplicationUser> hasher, string userName, string email, string password,
            string firstName, string lastName, string userType, string? phone)
        {
            var user = await context.Users.FirstOrDefaultAsync(u => u.Email == email);
            if (user != null) return user;

            // Avoid clashing with a UserName that a user may have registered manually.
            var finalUserName = userName;
            var suffix = 2;
            while (await context.Users.AnyAsync(u => u.UserName == finalUserName))
            {
                finalUserName = $"{userName}{suffix++}";
            }

            user = new ApplicationUser
            {
                Id = Guid.NewGuid().ToString(),
                UserName = finalUserName,
                Email = email,
                PasswordHash = hasher.HashPassword(new ApplicationUser(), password),
                FirstName = firstName,
                LastName = lastName,
                PhoneNumber = phone,
                UserType = userType,
                EmailConfirmed = true,
                CreatedAt = DateTime.UtcNow
            };
            context.Users.Add(user);
            await context.SaveChangesAsync();
            return user;
        }

        private static async Task EnsureUserRoleAsync(ApplicationDbContext context, ApplicationUser user, ApplicationRole role)
        {
            var exists = await context.UserRoles.AnyAsync(ur => ur.UserId == user.Id && ur.RoleId == role.Id);
            if (!exists)
            {
                context.UserRoles.Add(new ApplicationUserRole { UserId = user.Id, RoleId = role.Id });
                await context.SaveChangesAsync();
            }
        }

        private static async Task<Category> EnsureCategoryAsync(ApplicationDbContext context,
            string name, string description, int displayOrder, string iconUrl)
        {
            var cat = await context.Categories.FirstOrDefaultAsync(c => c.Name == name);
            if (cat != null) return cat;

            cat = new Category
            {
                Name = name,
                Description = description,
                DisplayOrder = displayOrder,
                IsActive = true,
                IconImageUrl = iconUrl,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            context.Categories.Add(cat);
            await context.SaveChangesAsync();
            return cat;
        }

        private static void AddPhoto(ApplicationDbContext context, int propertyId, string url, bool isPrimary, int order)
        {
            context.PropertyPhotos.Add(new PropertyPhoto
            {
                PropertyId = propertyId,
                ImageUrl = url,
                ThumbnailUrl = url,
                IsPrimary = isPrimary,
                DisplayOrder = order,
                UploadedAt = DateTime.Now
            });
        }

        private static async Task<ShippingAddress> EnsureAddressAsync(ApplicationDbContext context,
            ApplicationUser user, string fullName, string phone, string line1, string? line2,
            string city, string state, string postalCode, string country)
        {
            var existing = await context.ShippingAddresses
                .FirstOrDefaultAsync(a => a.UserId == user.Id);
            if (existing != null) return existing;

            var address = new ShippingAddress
            {
                UserId = user.Id,
                FullName = fullName,
                PhoneNumber = phone,
                AddressLine1 = line1,
                AddressLine2 = line2,
                City = city,
                State = state,
                PostalCode = postalCode,
                Country = country,
                IsDefault = true,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };
            context.ShippingAddresses.Add(address);
            await context.SaveChangesAsync();
            return address;
        }

        private static async Task EnsureBlockedDatesAsync(ApplicationDbContext context,
            int propertyId, DateTime start, DateTime end)
        {
            var exists = await context.BookedDates
                .AnyAsync(b => b.PropertyId == propertyId &&
                               b.StartDate.Date == start.Date);
            if (exists) return;

            context.BookedDates.Add(new BookedDate
            {
                PropertyId = propertyId,
                StartDate = start.Date,
                EndDate = end.Date,
                GuestName = "Owner hold",
                Status = "Blocked",
                CreatedAt = DateTime.UtcNow
            });
            await context.SaveChangesAsync();
        }
    }
}
