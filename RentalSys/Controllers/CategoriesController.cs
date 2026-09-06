using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using RentalSys.Data;
using RentalSys.Models;
using RentalSys.Models.Entities;
using Microsoft.AspNetCore.Authorization;

namespace RentalSys.Controllers
{
    [Authorize(Roles = "Admin,Owner")]
    public class CategoriesController : Controller
    {
        private readonly ApplicationDbContext _context;

        public CategoriesController(ApplicationDbContext context)
        {
            _context = context;
        }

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

        public async Task<IActionResult> Search(string term, string sort = "Name", int page = 1, int pageSize = 5)
        {
            try
            {
                var categories = await _context.Categories
                    .Include(c => c.SubCategories)
                    .Include(c => c.Properties)
                    .Where(c => c.ParentCategoryId == null)
                    .ToListAsync();

                // Filter
                if (!string.IsNullOrEmpty(term))
                {
                    categories = categories
                        .Where(c => c.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
                                    (c.Description != null && c.Description.Contains(term, StringComparison.OrdinalIgnoreCase)))
                        .ToList();
                }

                // Sort
                categories = sort switch
                {
                    "Name" => categories.OrderBy(c => c.Name).ToList(),
                    "NameDesc" => categories.OrderByDescending(c => c.Name).ToList(),
                    "Status" => categories.OrderBy(c => c.IsActive).ToList(),
                    "StatusDesc" => categories.OrderByDescending(c => c.IsActive).ToList(),
                    "Order" => categories.OrderBy(c => c.DisplayOrder).ToList(),
                    _ => categories.OrderBy(c => c.DisplayOrder).ToList()
                };

                // Paging
                var totalCount = categories.Count;
                var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
                var pagedCategories = categories.Skip((page - 1) * pageSize).Take(pageSize).ToList();

                ViewBag.CurrentPage = page;
                ViewBag.TotalPages = totalPages;
                ViewBag.Sort = sort;
                ViewBag.SearchTerm = term;

                return PartialView("_CategoryTablePartial", pagedCategories);
            }
            catch (Exception ex)
            {
                Console.WriteLine("ERROR in Search: " + ex.Message);
                return PartialView("_CategoryTablePartial", new List<Category>());
            }
        }

        public async Task<IActionResult> Details(int? id)
        {
            if (id == null) return NotFound();

            var category = await _context.Categories
                .Include(c => c.SubCategories)
                .Include(c => c.Properties)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (category == null) return NotFound();

            return View(category);
        }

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

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("Name,Description,ParentCategoryId,DisplayOrder,IsActive")] Category category, IFormFile IconImage)
        {
            if (ModelState.IsValid && category != null)
            {
                if (IconImage != null && IconImage.Length > 0)
                {
                    var fileName = Guid.NewGuid().ToString() + Path.GetExtension(IconImage.FileName);
                    var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/images/categories", fileName);

                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await IconImage.CopyToAsync(stream);
                    }

                    category.IconImageUrl = "/images/categories/" + fileName;
                }

                category.CreatedAt = DateTime.UtcNow;
                category.UpdatedAt = DateTime.UtcNow;
                _context.Add(category);
                await _context.SaveChangesAsync();
                return RedirectToAction(nameof(Index));
            }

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

        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null) return NotFound();

            var category = await _context.Categories.FindAsync(id);
            if (category == null) return NotFound();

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

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("Id,Name,Description,ParentCategoryId,DisplayOrder,IsActive,CreatedAt,IconImageUrl")] Category category, IFormFile IconImage)
        {
            if (id != category.Id) return NotFound();

            if (ModelState.IsValid)
            {
                try
                {
                    if (IconImage != null && IconImage.Length > 0)
                    {
                        if (!string.IsNullOrEmpty(category.IconImageUrl))
                        {
                            var oldFilePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", category.IconImageUrl.TrimStart('/'));
                            if (System.IO.File.Exists(oldFilePath))
                            {
                                System.IO.File.Delete(oldFilePath);
                            }
                        }

                        var fileName = Guid.NewGuid().ToString() + Path.GetExtension(IconImage.FileName);
                        var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/images/categories", fileName);

                        using (var stream = new FileStream(filePath, FileMode.Create))
                        {
                            await IconImage.CopyToAsync(stream);
                        }

                        category.IconImageUrl = "/images/categories/" + fileName;
                    }

                    category.UpdatedAt = DateTime.UtcNow;
                    _context.Update(category);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!CategoryExists(category.Id)) return NotFound();
                    throw;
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

        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null) return NotFound();

            var category = await _context.Categories
                .Include(c => c.SubCategories)
                .Include(c => c.Properties)
                .FirstOrDefaultAsync(m => m.Id == id);

            if (category == null) return NotFound();

            return View(category);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var category = await _context.Categories
                .Include(c => c.SubCategories)
                .Include(c => c.Properties)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (category == null) return RedirectToAction(nameof(Index));
            if (await _context.Properties.AnyAsync(p => p.CategoryId == id))
            {
                TempData["Error"] = $"Category \"{category.Name}\" cannot be deleted because it still has properties assigned to it. Reassign or delete its properties first.";
                return RedirectToAction(nameof(Index));
            }
            if (await _context.Categories.AnyAsync(c => c.ParentCategoryId == id))
            {
                TempData["Error"] = $"Category \"{category.Name}\" cannot be deleted because it has sub-categories. Delete or reassign its sub-categories first.";
                return RedirectToAction(nameof(Index));
            }

            _context.Categories.Remove(category);
            await _context.SaveChangesAsync();

            TempData["Message"] = $"Category \"{category.Name}\" deleted.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> UpdateOrder([FromBody] List<CategoryOrderDto> orders)
        {
            if (orders == null || !orders.Any()) return BadRequest();

            try
            {
                foreach (var item in orders)
                {
                    var category = await _context.Categories.FindAsync(item.Id);
                    if (category != null)
                    {
                        category.DisplayOrder = item.Order;
                        category.UpdatedAt = DateTime.UtcNow;
                    }
                }

                await _context.SaveChangesAsync();
                return Ok();
            }
            catch (Exception ex)
            {
                return StatusCode(500, ex.Message);
            }
        }

        private bool CategoryExists(int id)
        {
            return _context.Categories.Any(e => e.Id == id);
        }
    }
}