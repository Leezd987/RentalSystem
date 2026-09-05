using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalSys.Models.ViewModels;
using RentalSys.Services;

namespace RentalSys.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminUsersController : Controller
    {
        private readonly IUserService _userService;
        private readonly ILogger<AdminUsersController> _logger;

        public AdminUsersController(IUserService userService, ILogger<AdminUsersController> logger)
        {
            _userService = userService;
            _logger = logger;
        }

        public IActionResult Index()
        {
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> List(string? search, string? role, string? status, string? sortBy, int page = 1, int pageSize = 10)
        {
            var (users, totalCount) = await _userService.SearchAsync(search, role, status, sortBy, page, pageSize);

            var viewModels = users.Select(u => new UserListViewModel
            {
                Id = u.Id,
                UserName = u.UserName,
                Email = u.Email,
                FirstName = u.FirstName,
                LastName = u.LastName,
                PhoneNumber = u.PhoneNumber,
                UserType = u.UserType,
                ProfilePhoto = u.ProfilePhoto,
                IsBlocked = u.IsBlocked,
                EmailConfirmed = u.EmailConfirmed,
                CreatedAt = u.CreatedAt
            }).ToList();

            return Json(new
            {
                users = viewModels,
                totalCount,
                totalPages = (int)Math.Ceiling(totalCount / (double)pageSize),
                currentPage = page
            });
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(UserCreateViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            if (await _userService.GetByEmailAsync(model.Email) != null)
            {
                ModelState.AddModelError("Email", "An account with this email already exists.");
                return View(model);
            }

            await _userService.CreateAsync(
                model.UserName, model.Email, model.Password,
                model.FirstName, model.LastName, model.PhoneNumber ?? "",
                model.UserType, model.EmailConfirmed);

            TempData["Success"] = $"User '{model.UserName}' created successfully.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            var user = await _userService.GetByIdAsync(id);
            if (user == null) return NotFound();

            var model = new UserEditViewModel
            {
                Id = user.Id,
                FirstName = user.FirstName ?? "",
                LastName = user.LastName ?? "",
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                UserType = user.UserType ?? "Tenant"
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(UserEditViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var success = await _userService.UpdateAsync(
                model.Id, model.FirstName, model.LastName,
                model.Email, model.PhoneNumber ?? "", model.UserType);

            if (!success) return NotFound();

            TempData["Success"] = "User updated successfully.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Details(string id)
        {
            var user = await _userService.GetByIdAsync(id);
            if (user == null) return NotFound();

            var model = new UserListViewModel
            {
                Id = user.Id,
                UserName = user.UserName,
                Email = user.Email,
                FirstName = user.FirstName,
                LastName = user.LastName,
                PhoneNumber = user.PhoneNumber,
                UserType = user.UserType,
                ProfilePhoto = user.ProfilePhoto,
                IsBlocked = user.IsBlocked,
                EmailConfirmed = user.EmailConfirmed,
                CreatedAt = user.CreatedAt
            };

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Delete(string id)
        {
            var user = await _userService.GetByIdAsync(id);
            if (user == null) return NotFound();

            var model = new UserListViewModel
            {
                Id = user.Id,
                UserName = user.UserName,
                Email = user.Email,
                FirstName = user.FirstName,
                LastName = user.LastName,
                UserType = user.UserType
            };

            return View(model);
        }

        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            var success = await _userService.DeleteAsync(id);
            if (!success) return NotFound();

            TempData["Success"] = "User deleted successfully.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BlockUnblock(string id, bool block)
        {
            var success = await _userService.BlockUnblockAsync(id, block);
            if (!success) return NotFound();

            var action = block ? "blocked" : "unblocked";
            TempData["Success"] = $"User {action} successfully.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> ChangePassword(string id)
        {
            var user = await _userService.GetByIdAsync(id);
            if (user == null) return NotFound();

            var model = new UserChangePasswordViewModel
            {
                UserId = user.Id,
                UserName = user.UserName
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(UserChangePasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            if (await _userService.IsPasswordReusedAsync(model.UserId, model.NewPassword))
            {
                ModelState.AddModelError(string.Empty, "Your new password must not be the same as any of your previous 4 passwords.");
                return View(model);
            }

            var success = await _userService.ChangePasswordAsync(model.UserId, model.NewPassword);
            if (!success) return NotFound();

            TempData["Success"] = $"Password changed for '{model.UserName}'.";
            return RedirectToAction(nameof(Index));
        }
    }
}
