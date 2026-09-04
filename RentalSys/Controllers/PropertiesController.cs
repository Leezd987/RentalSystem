using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using RentalSys.Data;
using RentalSys.Models.Entities;

namespace RentalSys.Controllers
{
    public class PropertiesController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _webHostEnvironment;

        public PropertiesController(ApplicationDbContext context, IWebHostEnvironment webHostEnvironment)
        {
            _context = context;
            _webHostEnvironment = webHostEnvironment;
        }

        // GET: Properties
        public async Task<IActionResult> Index()
        {
            var properties = await _context.Properties
                .Include(p => p.Category)
                .Include(p => p.Photos)
                .ToListAsync();
            return View(properties);
        }

        // GET: Properties/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var property = await _context.Properties
                .Include(p => p.Category)
                .Include(p => p.Photos)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (property == null) return NotFound();

            return View(property);
        }

        // GET: Properties/Create
        public IActionResult Create()
        {
            ViewBag.Categories = _context.Categories
                .Where(c => c.IsActive && c.ParentCategoryId == null)
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.Name
                })
                .ToList();
            return View();
        }

        // POST: Properties/Create
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(IFormCollection form, List<IFormFile> Photos)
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

            _context.Add(property);
            await _context.SaveChangesAsync();

            // ========================================
            // PHOTO UPLOAD
            // ========================================

            if (Photos != null && Photos.Any())
            {
                int order = 0;
                foreach (var photo in Photos)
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
                            PropertyId = property.Id,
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

            return View(property);
        }

        // POST: Properties/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, IFormCollection form, List<IFormFile> Photos)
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

            if (Photos != null && Photos.Any())
            {
                int order = property.Photos?.Count ?? 0;
                foreach (var photo in Photos)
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
                            PropertyId = property.Id,
                            ImageUrl = "/images/properties/" + fileName,
                            ThumbnailUrl = "/images/properties/" + fileName,
                            IsPrimary = order == 0 && !property.Photos.Any(),
                            DisplayOrder = order,
                            UploadedAt = DateTime.UtcNow
                        };

                        _context.PropertyPhotos.Add(propertyPhoto);
                        order++;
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

        private bool PropertyExists(int id)
        {
            return _context.Properties.Any(e => e.Id == id);
        }
    }
}