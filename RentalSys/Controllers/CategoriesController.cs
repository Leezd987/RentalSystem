using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using RentalSys.Data;
using RentalSys.Models.Entities;

namespace RentalSys.Controllers
{
    public class CategoriesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public CategoriesController(ApplicationDbContext context)
        {
            _context = context;
        }

        // GET: Categories
        public async Task<IActionResult> Index()
        {
            var categories = await _context.Categories
                .Include(c => c.SubCategories)
                .Include(c => c.Properties)
                .Where(c => c.ParentCategoryId == null)
                .OrderBy(c => c.DisplayOrder)
                .ToListAsync();
            return View(categories);
        }

        // GET: Categories/Search
        public async Task<IActionResult> Search(string term)
        {
            try
            {
                var categories = await _context.Categories
                    .Include(c => c.SubCategories)
                    .Include(c => c.Properties)
                    .Where(c => c.ParentCategoryId == null)
                    .OrderBy(c => c.DisplayOrder)
                    .ToListAsync();

                if (!string.IsNullOrEmpty(term))
                {
                    categories = categories
                        .Where(c => c.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                                    (c.Description != null && c.Description.Contains(term, StringComparison.OrdinalIgnoreCase)))
                        .ToList();
                }

                return PartialView("_CategoryTablePartial", categories);
            }
            catch (Exception ex)
            {
                Console.WriteLine("ERROR in Search: " + ex.Message);
                return PartialView("_CategoryTablePartial", new List<Category>());
            }
        }

        // GET: Categories/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var category = await _context.Categories
                .Include(c => c.SubCategories)
                .Include(c => c.Properties)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (category == null)
            {
                return NotFound();
            }

            return View(category);
        }

        // GET: Categories/Create
        public IActionResult Create()
        {
            ViewBag.ParentCategories = _context.Categories
                .Where(c => c.ParentCategoryId == null)
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.Name
                })
                .ToList();
            return View();
        }

        // POST: Categories/Create - FIXED VERSION
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Name,Description,ParentCategoryId,DisplayOrder,IsActive")] Category category, IFormFile IconImage)
        {
            Console.WriteLine("=== CREATE METHOD CALLED ===");
            Console.WriteLine($"Name: {category.Name}");
            Console.WriteLine($"ParentCategoryId: {category.ParentCategoryId}");
            Console.WriteLine($"IsActive: {category.IsActive}");
            Console.WriteLine($"ModelState IsValid: {ModelState.IsValid}");

            if (!ModelState.IsValid)
            {
                var errors = ModelState.Values.SelectMany(v => v.Errors);
                foreach (var error in errors)
                {
                    Console.WriteLine("ERROR: " + error.ErrorMessage);
                }
                Console.WriteLine("ModelState is INVALID - Returning to view");
            }

            if (ModelState.IsValid && category != null)
            {
                Console.WriteLine("ModelState is VALID - Saving...");

                // Handle image upload
                if (IconImage != null && IconImage.Length > 0)
                {
                    var fileName = Guid.NewGuid().ToString() + Path.GetExtension(IconImage.FileName);
                    var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/images/categories", fileName);

                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await IconImage.CopyToAsync(stream);
                    }

                    category.IconImageUrl = "/images/categories/" + fileName;
                    Console.WriteLine("Image saved: " + category.IconImageUrl);
                }

                category.CreatedAt = DateTime.Now;
                category.UpdatedAt = DateTime.Now;

                Console.WriteLine("Adding to context...");
                _context.Add(category);

                Console.WriteLine("Saving to database...");
                await _context.SaveChangesAsync();

                Console.WriteLine("SAVED SUCCESSFULLY!");
                return RedirectToAction(nameof(Index));
            }

            Console.WriteLine("Returning to view with errors...");
            ViewBag.ParentCategories = _context.Categories
                .Where(c => c.ParentCategoryId == null)
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.Name
                })
                .ToList();

            return View(category);
        }

        // GET: Categories/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var category = await _context.Categories.FindAsync(id);
            if (category == null)
            {
                return NotFound();
            }
            ViewBag.ParentCategories = _context.Categories
                .Where(c => c.ParentCategoryId == null && c.Id != id)
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.Name
                })
                .ToList();
            return View(category);
        }

        // POST: Categories/Edit/5
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Name,Description,ParentCategoryId,DisplayOrder,IsActive,CreatedAt,IconImageUrl")] Category category, IFormFile IconImage)
        {
            if (id != category.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    // Handle image upload
                    if (IconImage != null && IconImage.Length > 0)
                    {
                        // Delete old image if exists
                        if (!string.IsNullOrEmpty(category.IconImageUrl))
                        {
                            var oldFilePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", category.IconImageUrl.TrimStart('/'));
                            if (System.IO.File.Exists(oldFilePath))
                            {
                                System.IO.File.Delete(oldFilePath);
                            }
                        }

                        // Save new image
                        var fileName = Guid.NewGuid().ToString() + Path.GetExtension(IconImage.FileName);
                        var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/images/categories", fileName);

                        using (var stream = new FileStream(filePath, FileMode.Create))
                        {
                            await IconImage.CopyToAsync(stream);
                        }

                        category.IconImageUrl = "/images/categories/" + fileName;
                        Console.WriteLine("Image updated: " + category.IconImageUrl);
                    }

                    category.UpdatedAt = DateTime.Now;
                    _context.Update(category);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!CategoryExists(category.Id))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
                return RedirectToAction(nameof(Index));
            }

            ViewBag.ParentCategories = _context.Categories
                .Where(c => c.ParentCategoryId == null && c.Id != id)
                .Select(c => new SelectListItem
                {
                    Value = c.Id.ToString(),
                    Text = c.Name
                })
                .ToList();

            return View(category);
        }

        // GET: Categories/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var category = await _context.Categories
                .Include(c => c.SubCategories)
                .Include(c => c.Properties)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (category == null)
            {
                return NotFound();
            }

            return View(category);
        }

        // POST: Categories/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var category = await _context.Categories.FindAsync(id);
            if (category != null)
            {
                _context.Categories.Remove(category);
            }
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool CategoryExists(int id)
        {
            return _context.Categories.Any(e => e.Id == id);
        }
    }
}