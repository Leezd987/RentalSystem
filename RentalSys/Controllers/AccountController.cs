using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using RentalSys.Models.ViewModels;
using RentalSys.Services;

namespace RentalSys.Controllers
{
    public class AccountController : Controller
    {
        private readonly IAuthService _authService;
        private readonly IEmailService _emailService;
        private readonly ICaptchaService _captchaService;
        private readonly IAuditService _auditService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<AccountController> _logger;

        public AccountController(
            IAuthService authService,
            IEmailService emailService,
            ICaptchaService captchaService,
            IAuditService auditService,
            IConfiguration configuration,
            ILogger<AccountController> logger)
        {
            _authService = authService;
            _emailService = emailService;
            _captchaService = captchaService;
            _auditService = auditService;
            _configuration = configuration;
            _logger = logger;
        }

        private bool IsEmailVerificationRequired =>
            bool.TryParse(_configuration["EmailVerification:Required"], out var required) && required;

        private bool Is2FAEnabled =>
            bool.TryParse(_configuration["TwoFactorAuth:Enabled"], out var enabled) && enabled;

        private string Ip => HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        private string UA => Request.Headers.UserAgent.ToString();

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Home");

            ViewBag.ReturnUrl = returnUrl;
            ViewBag.CaptchaQuestion = _captchaService.GenerateChallenge(HttpContext);
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            if (!_captchaService.ValidateAnswer(HttpContext, model.CaptchaAnswer))
            {
                ModelState.AddModelError(string.Empty, "Incorrect captcha answer.");
                ViewBag.CaptchaQuestion = _captchaService.GenerateChallenge(HttpContext);
                ViewBag.ReturnUrl = returnUrl;
                return View(model);
            }

            if (!ModelState.IsValid)
            {
                ViewBag.CaptchaQuestion = _captchaService.GenerateChallenge(HttpContext);
                ViewBag.ReturnUrl = returnUrl;
                return View(model);
            }

            var user = await _authService.GetByEmailAsync(model.Email);
            if (user == null)
            {
                await _authService.RecordLoginAttemptAsync(model.Email, false, Ip, UA, null);
                await _auditService.LogAsync(null, "Login Failed", $"Failed login attempt for {model.Email}", Ip, UA);
                ModelState.AddModelError(string.Empty, "Invalid email or password.");
                ViewBag.CaptchaQuestion = _captchaService.GenerateChallenge(HttpContext);
                ViewBag.ReturnUrl = returnUrl;
                return View(model);
            }

            if (user.IsBlocked)
            {
                await _auditService.LogAsync(user.Id, "Login Blocked", "Blocked user attempted login", Ip, UA);
                ModelState.AddModelError(string.Empty, "Your account has been blocked. Please contact support.");
                ViewBag.CaptchaQuestion = _captchaService.GenerateChallenge(HttpContext);
                ViewBag.ReturnUrl = returnUrl;
                return View(model);
            }

            var failedCount = await _authService.GetFailedLoginCountAsync(user.Email);
            if (failedCount >= 3)
            {
                await _auditService.LogAsync(user.Id, "Login Locked", "Account temporarily locked after 3 failed attempts", Ip, UA);
                ModelState.AddModelError(string.Empty, "Account temporarily locked due to multiple failed attempts. Please try again in 5 minutes.");
                ViewBag.CaptchaQuestion = _captchaService.GenerateChallenge(HttpContext);
                ViewBag.ReturnUrl = returnUrl;
                return View(model);
            }

            if (!await _authService.ValidatePasswordAsync(user, model.Password))
            {
                await _authService.RecordLoginAttemptAsync(user.Email, false, Ip, UA, user.Id);
                var remaining = 2 - failedCount;
                ModelState.AddModelError(string.Empty, remaining >= 0
                    ? $"Invalid email or password. {remaining + 1} attempt(s) remaining before lockout."
                    : "Account temporarily locked. Please try again in 5 minutes.");
                await _auditService.LogAsync(user.Id, "Login Failed", $"Wrong password ({remaining + 1} attempts left)", Ip, UA);
                ViewBag.CaptchaQuestion = _captchaService.GenerateChallenge(HttpContext);
                ViewBag.ReturnUrl = returnUrl;
                return View(model);
            }

            if (IsEmailVerificationRequired && !user.EmailConfirmed)
            {
                var otp = await _authService.GenerateEmailVerificationOtpAsync(user.Id);
                var emailSent = await TrySendEmailAsync(user.Email, "Email Verification - RentalSys",
                    $"Your verification code is: {otp}\nThis code expires in 10 minutes.");
                TempData["Info"] = emailSent
                    ? "Please verify your email first. A verification code has been sent."
                    : $"Please verify your email. Your code is: {otp}";
                return RedirectToAction("VerifyEmail", new { userId = user.Id });
            }

            if (Is2FAEnabled)
            {
                var code = await _authService.GenerateTwoFactorCodeAsync(user.Id);
                var emailSent = await TrySendEmailAsync(user.Email, "Two-Factor Authentication - RentalSys",
                    $"Your 2FA verification code is: {code}\nThis code expires in 5 minutes.");
                TempData["Info"] = emailSent
                    ? "A two-factor verification code has been sent to your email."
                    : $"Your 2FA code is: {code}";
                TempData["RememberMe"] = model.RememberMe;
                return RedirectToAction("TwoFactor", new { userId = user.Id });
            }

            await _authService.ClearFailedAttemptsAsync(user.Email);
            await _authService.RecordLoginAttemptAsync(user.Email, true, Ip, UA, user.Id);
            await _authService.SignInAsync(HttpContext, user, model.RememberMe);
            await _auditService.LogAsync(user.Id, "Login Success", null, Ip, UA);
            _logger.LogInformation("User {Email} logged in.", user.Email);

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return Redirect(returnUrl);

            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public IActionResult TwoFactor(string userId)
        {
            var model = new TwoFactorViewModel { UserId = userId };
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TwoFactor(TwoFactorViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var verified = await _authService.VerifyTwoFactorCodeAsync(model.UserId, model.Code);
            if (!verified)
            {
                ModelState.AddModelError("Code", "Invalid or expired verification code.");
                return View(model);
            }

            var user = await _authService.GetByIdAsync(model.UserId);
            if (user == null) return RedirectToAction("Login");

            await _authService.ClearFailedAttemptsAsync(user.Email);
            await _authService.RecordLoginAttemptAsync(user.Email, true, Ip, UA, user.Id);
            var rememberMe = TempData["RememberMe"] as bool? ?? false;
            await _authService.SignInAsync(HttpContext, user, rememberMe);
            await _auditService.LogAsync(user.Id, "Login Success (2FA)", null, Ip, UA);

            TempData["Success"] = "Two-factor authentication verified.";
            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public IActionResult Register()
        {
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Home");

            ViewBag.CaptchaQuestion = _captchaService.GenerateChallenge(HttpContext);
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (!_captchaService.ValidateAnswer(HttpContext, model.CaptchaAnswer))
            {
                ModelState.AddModelError(string.Empty, "Incorrect captcha answer.");
                ViewBag.CaptchaQuestion = _captchaService.GenerateChallenge(HttpContext);
                return View(model);
            }

            if (!ModelState.IsValid)
            {
                ViewBag.CaptchaQuestion = _captchaService.GenerateChallenge(HttpContext);
                return View(model);
            }

            if (await _authService.EmailExistsAsync(model.Email))
            {
                ModelState.AddModelError("Email", "An account with this email already exists.");
                ViewBag.CaptchaQuestion = _captchaService.GenerateChallenge(HttpContext);
                return View(model);
            }

            if (await _authService.UserNameExistsAsync(model.UserName))
            {
                ModelState.AddModelError("UserName", "This username is already taken.");
                ViewBag.CaptchaQuestion = _captchaService.GenerateChallenge(HttpContext);
                return View(model);
            }

            var user = await _authService.RegisterAsync(
                model.UserName, model.Email, model.Password,
                model.FirstName, model.LastName, model.UserType);

            await _auditService.LogAsync(user.Id, "User Registered", $"New {model.UserType} account created", Ip, UA);

            if (IsEmailVerificationRequired)
            {
                var otp = await _authService.GenerateEmailVerificationOtpAsync(user.Id);
                var emailSent = await TrySendEmailAsync(user.Email, "Email Verification - RentalSys",
                    $"Your verification code is: {otp}\nThis code expires in 10 minutes.");
                TempData["Success"] = "Account created!";
                TempData["Info"] = emailSent
                    ? "A verification code has been sent to your email."
                    : $"Your verification code is: {otp}";
                return RedirectToAction("VerifyEmail", new { userId = user.Id });
            }

            await _authService.SignInAsync(HttpContext, user, false);
            TempData["Success"] = "Account created successfully!";
            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public async Task<IActionResult> Logout()
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            await _authService.SignOutAsync(HttpContext);
            if (userId != null)
                await _auditService.LogAsync(userId, "Logout", null, Ip, UA);
            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public IActionResult VerifyEmail(string userId)
        {
            var model = new VerifyEmailViewModel { UserId = userId };
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> VerifyEmail(VerifyEmailViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var verified = await _authService.VerifyEmailOtpAsync(model.UserId, model.OtpCode);
            if (!verified)
            {
                ModelState.AddModelError("OtpCode", "Invalid or expired verification code.");
                return View(model);
            }

            var user = await _authService.GetByIdAsync(model.UserId);
            if (user != null)
            {
                await _authService.SignInAsync(HttpContext, user, false);
                await _auditService.LogAsync(user.Id, "Email Verified", null, Ip, UA);
            }

            TempData["Success"] = "Email verified successfully!";
            return RedirectToAction("Index", "Home");
        }

        [HttpGet]
        public IActionResult ForgotPassword()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = await _authService.GetByEmailAsync(model.Email);
            if (user == null)
            {
                TempData["Info"] = "If an account with that email exists, a password reset link has been sent.";
                return RedirectToAction("ForgotPasswordConfirmation");
            }

            var token = await _authService.GeneratePasswordResetTokenAsync(user.Id);
            var resetLink = Url.Action("ResetPassword", "Account",
                new { userId = user.Id, token }, Request.Scheme);

            var emailSent = await TrySendEmailAsync(user.Email, "Password Reset - RentalSys",
                $"Click the link to reset your password: {resetLink}\nThis link expires in 30 minutes.");

            if (!emailSent)
                TempData["Info"] = $"Password reset link (dev mode): {resetLink}";

            await _auditService.LogAsync(user.Id, "Password Reset Requested", null, Ip, UA);
            return RedirectToAction("ForgotPasswordConfirmation");
        }

        [HttpGet]
        public IActionResult ForgotPasswordConfirmation()
        {
            return View();
        }

        [HttpGet]
        public IActionResult ResetPassword(string userId, string token)
        {
            if (string.IsNullOrEmpty(userId) || string.IsNullOrEmpty(token))
                return BadRequest();

            var model = new ResetPasswordViewModel
            {
                UserId = userId,
                Token = token
            };
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(ResetPasswordViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var valid = await _authService.ValidatePasswordResetTokenAsync(model.UserId, model.Token);
            if (!valid)
            {
                ModelState.AddModelError(string.Empty, "Invalid or expired reset token.");
                return View(model);
            }

            var success = await _authService.ResetPasswordAsync(model.UserId, model.Token, model.NewPassword);
            if (!success)
            {
                ModelState.AddModelError(string.Empty, "Failed to reset password.");
                return View(model);
            }

            await _auditService.LogAsync(model.UserId, "Password Reset Completed", null, Ip, UA);
            TempData["Success"] = "Password reset successfully. Please log in.";
            return RedirectToAction("Login");
        }

        [HttpGet]
        public IActionResult AccessDenied()
        {
            return View();
        }

        private async Task<bool> TrySendEmailAsync(string toEmail, string subject, string body)
        {
            try
            {
                await _emailService.SendEmailAsync(toEmail, subject, body);
                return true;
            }
            catch
            {
                return false;
            }
        }
    }
}
