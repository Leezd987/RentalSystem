using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using RentalSys.Data;
using RentalSys.Models.Entities;
using QRCoder;
using System.Drawing;
using System.Drawing.Imaging;
using CsvHelper;
using System.Globalization;
using System.Text;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;
using Microsoft.AspNetCore.Authorization;

namespace RentalSys.Controllers
{
    [Authorize(Roles = "Admin,Owner")]
    public class PropertiesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _webHostEnvironment;

        public PropertiesController(ApplicationDbContext context, IWebHostEnvironment webHostEnvironment)
        {
            _context = context;
            _webHostEnvironment = webHostEnvironment;
        }

        private async Task<List<SelectListItem>> GetOwnerOptionsAsync(string? selectedId = null)
        {
            var ownerIds = await _context.UserRoles
                .Where(ur => ur.Role != null && ur.Role.Name == "Owner")
                .Select(ur => ur.UserId)
                .Distinct()
                .ToListAsync();

            var owners = await _context.Users
                .Where(u => ownerIds.Contains(u.Id))
                .OrderBy(u => u.UserName)
                .ToListAsync();

            return owners.Select(u => new SelectListItem
            {
                Value = u.Id,
                Text = $"{u.UserName} ({u.Email})",
                Selected = u.Id == selectedId
            }).ToList();
        }

        // GET: Properties
        public async Task<IActionResult> Index()
        {
            var properties = await _context.Properties
                .Include(p => p.Category)
                .Include(p => p.Photos)
                .Include(p => p.Owner)
                .ToListAsync();
            return View(properties);
        }

        // GET: Properties/Search
        public async Task<IActionResult> Search(string term, string sort = "Title", int page = 1, int pageSize = 5)
        {
            try
            {
                var properties = await _context.Properties
                    .Include(p => p.Category)
                    .Include(p => p.Photos)
                    .Include(p => p.Owner)
                    .ToListAsync();

                if (!string.IsNullOrEmpty(term))
                {
                    properties = properties
                        .Where(p => p.Title.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                                    (p.Description != null && p.Description.Contains(term, StringComparison.OrdinalIgnoreCase)) ||
                                    p.Address.Contains(term, StringComparison.OrdinalIgnoreCase))
                        .ToList();
                }

                properties = sort switch
                {
                    "Title" => properties.OrderBy(p => p.Title).ToList(),
                    "TitleDesc" => properties.OrderByDescending(p => p.Title).ToList(),
                    "Price" => properties.OrderBy(p => p.Price).ToList(),
                    "PriceDesc" => properties.OrderByDescending(p => p.Price).ToList(),
                    "Status" => properties.OrderBy(p => p.Status).ToList(),
                    "StatusDesc" => properties.OrderByDescending(p => p.Status).ToList(),
                    _ => properties.OrderBy(p => p.Title).ToList()
                };

                var totalCount = properties.Count;
                var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
                var pagedProperties = properties.Skip((page - 1) * pageSize).Take(pageSize).ToList();

                ViewBag.CurrentPage = page;
                ViewBag.TotalPages = totalPages;
                ViewBag.Sort = sort;
                ViewBag.SearchTerm = term;

                return PartialView("_PropertyTablePartial", pagedProperties);
            }
            catch (Exception ex)
            {
                Console.WriteLine("ERROR in Search: " + ex.Message);
                return PartialView("_PropertyTablePartial", new List<Property>());
            }
        }

        // GET: Properties/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var property = await _context.Properties
                .Include(p => p.Category)
                .Include(p => p.Photos)
                .Include(p => p.Owner)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (property == null) return NotFound();

            return View(property);
        }

        // GET: Properties/AvailabilityCalendar/5
        public async Task<IActionResult> AvailabilityCalendar(int? id)
        {
            if (id == null) return NotFound();

            var property = await _context.Properties
                .Include(p => p.Category)
                .Include(p => p.Photos)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (property == null) return NotFound();

            var bookedDates = await _context.BookedDates
                .Where(b => b.PropertyId == id)
                .ToListAsync();

            ViewBag.BookedDates = bookedDates;
            ViewBag.PropertyId = id;

            return View(property);
        }

        // POST: Properties/AddBookedDate
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddBookedDate(int propertyId, DateTime startDate, DateTime endDate, string guestName)
        {
            if (startDate > endDate)
            {
                TempData["Error"] = "Start date cannot be after end date.";
                return RedirectToAction("AvailabilityCalendar", new { id = propertyId });
            }

            var bookedDate = new BookedDate
            {
                PropertyId = propertyId,
                StartDate = startDate,
                EndDate = endDate,
                GuestName = guestName ?? "Guest",
                CreatedAt = DateTime.UtcNow
            };

            _context.BookedDates.Add(bookedDate);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Date booked successfully!";
            return RedirectToAction("AvailabilityCalendar", new { id = propertyId });
        }

        // POST: Properties/DeleteBookedDate
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteBookedDate(int id)
        {
            var bookedDate = await _context.BookedDates.FindAsync(id);
            if (bookedDate == null) return NotFound();

            var propertyId = bookedDate.PropertyId;
            _context.BookedDates.Remove(bookedDate);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Booking removed.";
            return RedirectToAction("AvailabilityCalendar", new { id = propertyId });
        }


        // GET: Properties/Create
        public async Task<IActionResult> Create()
        {
            ViewBag.Categories = _context.Categories
                .Where(c => c.IsActive && c.ParentCategoryId == null)
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.Name
                })
                .ToList();

            var currentUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            ViewBag.Owners = await GetOwnerOptionsAsync(currentUserId);

            return View();
        }

        // POST: Properties/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(IFormCollection form)
        {
            var property = new Property();

            property.Title = form["Title"];
            property.Description = form["Description"];
            property.Price = decimal.Parse(form["Price"]);
            property.Address = form["Address"];
            property.CategoryId = int.Parse(form["CategoryId"]);
            property.Status = Enum.Parse<PropertyStatus>(form["Status"]);
            property.AreaSize = string.IsNullOrEmpty(form["AreaSize"]) ? null : int.Parse(form["AreaSize"]);
            property.Bedrooms = string.IsNullOrEmpty(form["Bedrooms"]) ? null : int.Parse(form["Bedrooms"]);
            property.Bathrooms = string.IsNullOrEmpty(form["Bathrooms"]) ? null : int.Parse(form["Bathrooms"]);
            property.TotalUnits = int.Parse(form["TotalUnits"]);
            property.AvailableUnits = int.Parse(form["AvailableUnits"]);
            property.IsFeatured = form["IsFeatured"].Contains("true");
            property.Latitude = form["Latitude"];
            property.Longitude = form["Longitude"];
            property.VideoUrl = form["VideoUrl"];
            var rawOwner = form["OwnerId"];
            property.OwnerId = string.IsNullOrWhiteSpace(rawOwner) ? null : rawOwner.ToString().Trim();

            bool hasError = false;

            if (property.AreaSize.HasValue && (property.AreaSize < 100 || property.AreaSize > 50000))
            {
                ModelState.AddModelError("AreaSize", "Area must be between 100 and 50,000 sq ft");
                hasError = true;
            }

            if (property.Bedrooms.HasValue && (property.Bedrooms < 0 || property.Bedrooms > 10))
            {
                ModelState.AddModelError("Bedrooms", "Bedrooms must be between 0 and 10");
                hasError = true;
            }

            if (property.Bathrooms.HasValue && (property.Bathrooms < 0 || property.Bathrooms > 10))
            {
                ModelState.AddModelError("Bathrooms", "Bathrooms must be between 0 and 10");
                hasError = true;
            }

            if (property.TotalUnits < 1 || property.TotalUnits > 100)
            {
                ModelState.AddModelError("TotalUnits", "Total Units must be between 1 and 100");
                hasError = true;
            }

            if (property.AvailableUnits < 0 || property.AvailableUnits > 100)
            {
                ModelState.AddModelError("AvailableUnits", "Available Units must be between 0 and 100");
                hasError = true;
            }

            if (property.AvailableUnits > property.TotalUnits)
            {
                ModelState.AddModelError("AvailableUnits", "Available Units cannot be greater than Total Units");
                hasError = true;
            }

            if (hasError)
            {
                ViewBag.Categories = _context.Categories
                    .Where(c => c.IsActive && c.ParentCategoryId == null)
                    .Select(c => new SelectListItem
                    {
                        Value = c.Id.ToString(),
                        Text = c.Name
                    })
                    .ToList();
                return View(property);
            }

            property.CreatedAt = DateTime.UtcNow;
            property.UpdatedAt = DateTime.UtcNow;

            // ========================================
            // STEP 1: SAVE PROPERTY FIRST
            // ========================================
            _context.Add(property);
            await _context.SaveChangesAsync();

            // ========================================
            // STEP 2: SAVE PHOTOS (MUST USE property.Id)
            // ========================================
            var files = Request.Form.Files;
            if (files != null && files.Any())
            {
                int order = 0;
                foreach (var photo in files)
                {
                    if (photo.Length > 0)
                    {
                        var fileName = Guid.NewGuid().ToString() + Path.GetExtension(photo.FileName);
                        var uploadDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/images/properties");

                        if (!Directory.Exists(uploadDir))
                        {
                            Directory.CreateDirectory(uploadDir);
                        }

                        var filePath = Path.Combine(uploadDir, fileName);

                        using (var stream = new FileStream(filePath, FileMode.Create))
                        {
                            await photo.CopyToAsync(stream);
                        }

                        var propertyPhoto = new PropertyPhoto
                        {
                            PropertyId = property.Id,  // ← THIS IS THE FIX
                            ImageUrl = "/images/properties/" + fileName,
                            ThumbnailUrl = "/images/properties/" + fileName,
                            IsPrimary = order == 0,
                            DisplayOrder = order,
                            UploadedAt = DateTime.UtcNow
                        };

                        _context.PropertyPhotos.Add(propertyPhoto);
                        order++;
                    }
                }
                await _context.SaveChangesAsync();
            }

            return RedirectToAction(nameof(Index));
        }

        // GET: Properties/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var property = await _context.Properties
                .Include(p => p.Category)
                .Include(p => p.Photos)
                .Include(p => p.Owner)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (property == null) return NotFound();

            ViewBag.Categories = _context.Categories
                .Where(c => c.IsActive && c.ParentCategoryId == null)
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.Name
                })
                .ToList();

            ViewBag.Owners = await GetOwnerOptionsAsync(property.OwnerId);

            return View(property);
        }

        // POST: Properties/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, IFormCollection form)
        {
            var property = await _context.Properties
                .Include(p => p.Photos)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (property == null) return NotFound();

            property.Title = form["Title"];
            property.Description = form["Description"];
            property.Price = decimal.Parse(form["Price"]);
            property.Address = form["Address"];
            property.CategoryId = int.Parse(form["CategoryId"]);
            property.Status = Enum.Parse<PropertyStatus>(form["Status"]);
            property.AreaSize = string.IsNullOrEmpty(form["AreaSize"]) ? null : int.Parse(form["AreaSize"]);
            property.Bedrooms = string.IsNullOrEmpty(form["Bedrooms"]) ? null : int.Parse(form["Bedrooms"]);
            property.Bathrooms = string.IsNullOrEmpty(form["Bathrooms"]) ? null : int.Parse(form["Bathrooms"]);
            property.TotalUnits = int.Parse(form["TotalUnits"]);
            property.AvailableUnits = int.Parse(form["AvailableUnits"]);
            property.IsFeatured = form["IsFeatured"].Contains("true");
            property.Latitude = form["Latitude"];
            property.Longitude = form["Longitude"];
            property.VideoUrl = form["VideoUrl"];
            var rawOwner = form["OwnerId"];
            property.OwnerId = string.IsNullOrWhiteSpace(rawOwner) ? null : rawOwner.ToString().Trim();

            bool hasError = false;

            if (property.AreaSize.HasValue && (property.AreaSize < 100 || property.AreaSize > 50000))
            {
                ModelState.AddModelError("AreaSize", "Area must be between 100 and 50,000 sq ft");
                hasError = true;
            }

            if (property.Bedrooms.HasValue && (property.Bedrooms < 0 || property.Bedrooms > 10))
            {
                ModelState.AddModelError("Bedrooms", "Bedrooms must be between 0 and 10");
                hasError = true;
            }

            if (property.Bathrooms.HasValue && (property.Bathrooms < 0 || property.Bathrooms > 10))
            {
                ModelState.AddModelError("Bathrooms", "Bathrooms must be between 0 and 10");
                hasError = true;
            }

            if (property.TotalUnits < 1 || property.TotalUnits > 100)
            {
                ModelState.AddModelError("TotalUnits", "Total Units must be between 1 and 100");
                hasError = true;
            }

            if (property.AvailableUnits < 0 || property.AvailableUnits > 100)
            {
                ModelState.AddModelError("AvailableUnits", "Available Units must be between 0 and 100");
                hasError = true;
            }

            if (property.AvailableUnits > property.TotalUnits)
            {
                ModelState.AddModelError("AvailableUnits", "Available Units cannot be greater than Total Units");
                hasError = true;
            }

            if (hasError)
            {
                ViewBag.Categories = _context.Categories
                    .Where(c => c.IsActive && c.ParentCategoryId == null)
                    .Select(c => new SelectListItem
                    {
                        Value = c.Id.ToString(),
                        Text = c.Name
                    })
                    .ToList();
                return View(property);
            }

            property.UpdatedAt = DateTime.UtcNow;

            // ========================================
            // PHOTO UPLOAD
            // ========================================
            var files = Request.Form.Files;
            if (files != null && files.Any())
            {
                int order = property.Photos?.Count ?? 0;
                bool firstNew = true;
                foreach (var photo in files)
                {
                    if (photo.Length > 0)
                    {
                        var fileName = Guid.NewGuid().ToString() + Path.GetExtension(photo.FileName);
                        var uploadDir = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/images/properties");

                        if (!Directory.Exists(uploadDir))
                        {
                            Directory.CreateDirectory(uploadDir);
                        }

                        var filePath = Path.Combine(uploadDir, fileName);

                        using (var stream = new FileStream(filePath, FileMode.Create))
                        {
                            await photo.CopyToAsync(stream);
                        }

                        if (firstNew)
                        {
                            var currentPrimary = property.Photos?.FirstOrDefault(p => p.IsPrimary);
                            if (currentPrimary != null)
                            {
                                currentPrimary.IsPrimary = false;
                            }
                        }

                        var propertyPhoto = new PropertyPhoto
                        {
                            PropertyId = property.Id,
                            ImageUrl = "/images/properties/" + fileName,
                            ThumbnailUrl = "/images/properties/" + fileName,
                            IsPrimary = firstNew,
                            DisplayOrder = order,
                            UploadedAt = DateTime.UtcNow
                        };

                        _context.PropertyPhotos.Add(propertyPhoto);
                        order++;
                        firstNew = false;
                    }
                }
                await _context.SaveChangesAsync();
            }

            _context.Update(property);
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        // GET: Properties/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var property = await _context.Properties
                .Include(p => p.Category)
                .Include(p => p.Photos)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (property == null) return NotFound();

            return View(property);
        }

        // POST: Properties/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var property = await _context.Properties.FindAsync(id);
            if (property != null)
            {
                _context.Properties.Remove(property);
                await _context.SaveChangesAsync();
            }
            return RedirectToAction(nameof(Index));
        }

        // POST: Delete Photo
        [HttpPost]
        public async Task<IActionResult> DeletePhoto(int id)
        {
            var photo = await _context.PropertyPhotos.FindAsync(id);
            if (photo == null) return NotFound();

            var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", photo.ImageUrl.TrimStart('/'));
            if (System.IO.File.Exists(filePath))
            {
                System.IO.File.Delete(filePath);
            }

            _context.PropertyPhotos.Remove(photo);
            await _context.SaveChangesAsync();
            return RedirectToAction("Edit", new { id = photo.PropertyId });
        }

        // POST: Rotate Photo
        [HttpPost]
        public async Task<IActionResult> RotatePhoto(int id, int degrees)
        {
            var photo = await _context.PropertyPhotos.FindAsync(id);
            if (photo == null) return NotFound();

            var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", photo.ImageUrl.TrimStart('/'));
            if (!System.IO.File.Exists(filePath)) return NotFound();

            try
            {
                using (var image = await SixLabors.ImageSharp.Image.LoadAsync(filePath))
                {
                    image.Mutate(x => x.Rotate(degrees));
                    await image.SaveAsync(filePath);
                }
                return Ok();
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        // GET: Generate QR Code - Shows in Details
        public async Task<IActionResult> GenerateQRCode(int id)
        {
            var property = await _context.Properties
                .Include(p => p.Category)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (property == null) return NotFound();

            var qrContent = $"Property: {property.Title}\n";
            qrContent += $"Address: {property.Address}\n";
            qrContent += $"Price: RM {property.Price}\n";
            qrContent += $"Category: {property.Category?.Name}\n";
            qrContent += $"Status: {property.Status}\n";
            qrContent += $"View at: https://localhost:5001/Properties/Details/{property.Id}";

            using (var qrGenerator = new QRCodeGenerator())
            {
                var qrCodeData = qrGenerator.CreateQrCode(qrContent, QRCodeGenerator.ECCLevel.Q);
                using (var qrCode = new QRCode(qrCodeData))
                {
                    using (var qrBitmap = qrCode.GetGraphic(20))
                    {
                        using (var ms = new MemoryStream())
                        {
                            qrBitmap.Save(ms, ImageFormat.Png);
                            var base64 = Convert.ToBase64String(ms.ToArray());
                            ViewBag.QRCode = $"data:image/png;base64,{base64}";
                        }
                    }
                }
            }

            return View("Details", property);

        }

        // GET: Generate QR Code Image - Shows in List
        public async Task<IActionResult> GenerateQRCodeImage(int id)
        {
            var property = await _context.Properties
                .Include(p => p.Category)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (property == null) return NotFound();

            var qrContent = $"Property: {property.Title}\n";
            qrContent += $"Address: {property.Address}\n";
            qrContent += $"Price: RM {property.Price}\n";
            qrContent += $"Category: {property.Category?.Name}\n";
            qrContent += $"Status: {property.Status}\n";

            using (var qrGenerator = new QRCodeGenerator())
            {
                var qrCodeData = qrGenerator.CreateQrCode(qrContent, QRCodeGenerator.ECCLevel.Q);
                using (var qrCode = new QRCode(qrCodeData))
                {
                    using (var qrBitmap = qrCode.GetGraphic(10))
                    {
                        using (var ms = new MemoryStream())
                        {
                            qrBitmap.Save(ms, ImageFormat.Png);
                            var imageBytes = ms.ToArray();
                            return File(imageBytes, "image/png");
                        }
                    }
                }
            }
        }

        [HttpGet]
        public IActionResult ImportCSV()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ImportCSV(IFormFile csvFile)
        {
            if (csvFile == null || csvFile.Length == 0)
            {
                ModelState.AddModelError("", "Please select a CSV file.");
                return View();
            }

            if (!csvFile.FileName.EndsWith(".csv"))
            {
                ModelState.AddModelError("", "Please select a CSV file.");
                return View();
            }

            var importedCount = 0;
            var errorCount = 0;
            var errors = new List<string>();

            try
            {
                using (var reader = new StreamReader(csvFile.OpenReadStream()))
                using (var csv = new CsvReader(reader, CultureInfo.InvariantCulture))
                {
                    csv.Read();
                    csv.ReadHeader();

                    while (csv.Read())
                    {
                        try
                        {
                            var title = csv.GetField("Title");
                            var description = csv.GetField("Description");
                            var price = csv.GetField<decimal>("Price");
                            var address = csv.GetField("Address");
                            var categoryName = csv.GetField("CategoryName");
                            var status = csv.GetField("Status");
                            var areaSize = csv.GetField<int?>("AreaSize");
                            var bedrooms = csv.GetField<int?>("Bedrooms");
                            var bathrooms = csv.GetField<int?>("Bathrooms");
                            var totalUnits = csv.GetField<int>("TotalUnits");
                            var availableUnits = csv.GetField<int>("AvailableUnits");
                            var isFeatured = csv.GetField<bool>("IsFeatured");

                            var category = await _context.Categories
                                .FirstOrDefaultAsync(c => c.Name == categoryName);

                            if (category == null)
                            {
                                errors.Add($"Category '{categoryName}' not found.");
                                errorCount++;
                                continue;
                            }

                            if (!Enum.TryParse<PropertyStatus>(status, true, out var propertyStatus))
                            {
                                errors.Add($"Invalid status '{status}' for property '{title}'");
                                errorCount++;
                                continue;
                            }

                            var property = new Property
                            {
                                Title = title,
                                Description = description,
                                Price = price,
                                Address = address,
                                CategoryId = category.Id,
                                Status = propertyStatus,
                                AreaSize = areaSize,
                                Bedrooms = bedrooms,
                                Bathrooms = bathrooms,
                                TotalUnits = totalUnits,
                                AvailableUnits = availableUnits,
                                IsFeatured = isFeatured,
                                CreatedAt = DateTime.UtcNow,
                                UpdatedAt = DateTime.UtcNow
                            };

                            _context.Properties.Add(property);
                            importedCount++;
                        }
                        catch (Exception ex)
                        {
                            errors.Add($"Error: {ex.Message}");
                            errorCount++;
                        }
                    }
                }

                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", $"Error processing file: {ex.Message}");
                return View();
            }

            TempData["Success"] = $"Successfully imported {importedCount} properties. {errorCount} errors.";
            return RedirectToAction(nameof(Index));
        }

        public IActionResult DownloadTemplate()
        {
            var csv = new StringBuilder();
            csv.AppendLine("Title,Description,Price,Address,CategoryName,Status,AreaSize,Bedrooms,Bathrooms,TotalUnits,AvailableUnits,IsFeatured");
            csv.AppendLine("Sample Apartment,Fully furnished,1500,123 Jalan SS2,Residential,Available,850,3,2,5,3,true");
            csv.AppendLine("Sample Landed House,Corner lot,2500,456 Jalan 17,Residential,Available,2000,4,3,1,1,false");
            csv.AppendLine("Sample Shop Lot,High traffic area,3000,123 Jalan SS2,Commercial,Available,1200,0,1,2,1,false");

            var bytes = Encoding.UTF8.GetBytes(csv.ToString());
            return File(bytes, "text/csv", "PropertyTemplate.csv");
        }

        private bool PropertyExists(int id)
        {
            return _context.Properties.Any(e => e.Id == id);
        }
    }
}