using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalSys.Models.ViewModels;
using RentalSys.Services;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Processing;

namespace RentalSys.Controllers
{
    [Authorize]
    public class ProfileController : Controller
    {
        private readonly IUserService _userService;
        private readonly ICurrentUserService _currentUser;
        private readonly IAuditService _auditService;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<ProfileController> _logger;

        public ProfileController(
            IUserService userService,
            ICurrentUserService currentUser,
            IAuditService auditService,
            IWebHostEnvironment env,
            ILogger<ProfileController> logger)
        {
            _userService = userService;
            _currentUser = currentUser;
            _auditService = auditService;
            _env = env;
            _logger = logger;
        }

        private string Ip => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        private string UA => Request.Headers.UserAgent.ToString();

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = _currentUser.GetCurrentUserId();
            var user = await _userService.GetByIdAsync(userId);
            if (user == null) return NotFound();

            var model = new ProfileViewModel
            {
                Id = user.Id,
                UserName = user.UserName,
                Email = user.Email,
                UserType = user.UserType,
                ProfilePhoto = user.ProfilePhoto,
                CreatedAt = user.CreatedAt,
                EmailConfirmed = user.EmailConfirmed,
                FirstName = user.FirstName ?? "",
                LastName = user.LastName ?? "",
                PhoneNumber = user.PhoneNumber,
                DateOfBirth = user.DateOfBirth
            };

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(ProfileViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var success = await _userService.UpdateProfileAsync(
                model.Id, model.FirstName, model.LastName,
                model.PhoneNumber ?? "", model.DateOfBirth);

            if (!success) return NotFound();

            await _auditService.LogAsync(model.Id, "Profile Updated", null, Ip, UA);
            TempData["Success"] = "Profile updated successfully.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UploadPhoto(ProfilePhotoViewModel model)
        {
            var userId = _currentUser.GetCurrentUserId();
            var user = await _userService.GetByIdAsync(userId);
            if (user == null) return NotFound();

            if (model.PhotoFile == null || model.PhotoFile.Length == 0)
            {
                TempData["Error"] = "Please select a photo.";
                return RedirectToAction(nameof(Index));
            }

            var uploadsDir = Path.Combine(_env.WebRootPath, "uploads", "profiles");
            Directory.CreateDirectory(uploadsDir);

            var ext = Path.GetExtension(model.PhotoFile.FileName).ToLower();
            var fileName = $"{userId}_{DateTime.UtcNow.Ticks}{ext}";
            var filePath = Path.Combine(uploadsDir, fileName);

            // Use SixLabors.ImageSharp to resize the photo
            using (var inputStream = model.PhotoFile.OpenReadStream())
            using (var image = Image.Load(inputStream))
            {
                image.Mutate(ctx => ctx.Resize(new ResizeOptions
                {
                    Size = new Size(300, 300),
                    Mode = ResizeMode.Crop,
                    Position = AnchorPositionMode.Center
                }));
                await image.SaveAsync(filePath);
            }

            // Delete old photo if exists
            if (!string.IsNullOrEmpty(user.ProfilePhoto) && user.ProfilePhoto.StartsWith("/uploads/"))
            {
                var oldPath = Path.Combine(_env.WebRootPath, user.ProfilePhoto.TrimStart('/'));
                if (System.IO.File.Exists(oldPath))
                    System.IO.File.Delete(oldPath);
            }

            var photoUrl = $"/uploads/profiles/{fileName}";
            await _userService.UpdateProfilePhotoAsync(userId, photoUrl);
            await _auditService.LogAsync(userId, "Profile Photo Updated", photoUrl, Ip, UA);

            TempData["Success"] = "Profile photo updated.";
            return RedirectToAction(nameof(Index));
        }
    }
}
