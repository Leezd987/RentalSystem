using System.Security.Claims;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using RentalSys.Data;
using RentalSys.Models;
using RentalSys.Models.Entities;

namespace RentalSys.Services
{
    public class AuthService : IAuthService
    {
        private readonly ApplicationDbContext _context;
        private readonly PasswordHasher<ApplicationUser> _passwordHasher;
        private const int MaxFailedAttempts = 3;
        private const int LockoutMinutes = 5;
        private const int OtpLength = 6;
        private const int OtpExpiryMinutes = 10;
        private const int ResetTokenExpiryMinutes = 30;
        private const int PasswordHistoryCount = 4;

        public AuthService(ApplicationDbContext context)
        {
            _context = context;
            _passwordHasher = new PasswordHasher<ApplicationUser>();
        }

        public async Task<ApplicationUser?> GetByEmailAsync(string email)
        {
            return await _context.Users.FirstOrDefaultAsync(u => u.Email == email);
        }

        public async Task<ApplicationUser?> GetByIdAsync(string id)
        {
            return await _context.Users.FindAsync(id);
        }

        public async Task<ApplicationUser?> GetByUserNameAsync(string userName)
        {
            return await _context.Users.FirstOrDefaultAsync(u => u.UserName == userName);
        }

        public async Task<bool> EmailExistsAsync(string email)
        {
            return await _context.Users.AnyAsync(u => u.Email == email);
        }

        public async Task<bool> UserNameExistsAsync(string userName)
        {
            return await _context.Users.AnyAsync(u => u.UserName == userName);
        }

        public async Task<ApplicationUser> RegisterAsync(string userName, string email, string password, string firstName, string lastName, string userType)
        {
            var user = new ApplicationUser
            {
                Id = Guid.NewGuid().ToString(),
                UserName = userName,
                Email = email,
                FirstName = firstName,
                LastName = lastName,
                UserType = userType,
                CreatedAt = DateTime.UtcNow,
                EmailConfirmed = false
            };

            user.PasswordHash = _passwordHasher.HashPassword(user, password);

            _context.Users.Add(user);
            _context.PasswordHistories.Add(new PasswordHistory
            {
                UserId = user.Id,
                PasswordHash = user.PasswordHash,
                CreatedAt = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();

            var role = await _context.Roles.FirstOrDefaultAsync(r => r.Name == userType);
            if (role != null)
            {
                _context.UserRoles.Add(new ApplicationUserRole
                {
                    UserId = user.Id,
                    RoleId = role.Id
                });
                await _context.SaveChangesAsync();
            }

            return user;
        }

        public async Task<bool> ValidatePasswordAsync(ApplicationUser user, string password)
        {
            if (user.IsBlocked) return false;

            var failedCount = await GetFailedLoginCountAsync(user.Email);
            if (failedCount >= MaxFailedAttempts)
            {
                var lastAttempt = await _context.LoginAttempts
                    .Where(l => l.Email == user.Email && !l.IsSuccessful)
                    .OrderByDescending(l => l.AttemptedAt)
                    .FirstOrDefaultAsync();

                if (lastAttempt != null && lastAttempt.AttemptedAt.AddMinutes(LockoutMinutes) > DateTime.UtcNow)
                    return false;
            }

            var result = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash ?? "", password);
            return result == PasswordVerificationResult.Success;
        }

        public async Task<List<ApplicationRole>> GetUserRolesAsync(ApplicationUser user)
        {
            return await _context.UserRoles
                .Where(ur => ur.UserId == user.Id)
                .Select(ur => ur.Role!)
                .ToListAsync();
        }

        public async Task SignInAsync(HttpContext httpContext, ApplicationUser user, bool isPersistent)
        {
            var roles = await GetUserRolesAsync(user);
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id),
                new Claim(ClaimTypes.Name, user.UserName),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim("FirstName", user.FirstName ?? ""),
                new Claim("LastName", user.LastName ?? ""),
                new Claim("ProfilePhoto", user.ProfilePhoto ?? "")
            };

            foreach (var role in roles)
            {
                claims.Add(new Claim(ClaimTypes.Role, role.Name));
            }

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            await httpContext.SignInAsync(
                CookieAuthenticationDefaults.AuthenticationScheme,
                principal,
                new AuthenticationProperties
                {
                    IsPersistent = isPersistent,
                    ExpiresUtc = DateTimeOffset.UtcNow.AddHours(8)
                });
        }

        public async Task SignOutAsync(HttpContext httpContext)
        {
            await httpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        }

        public async Task<int> GetFailedLoginCountAsync(string email)
        {
            var cutoff = DateTime.UtcNow.AddMinutes(-LockoutMinutes);
            return await _context.LoginAttempts
                .CountAsync(l => l.Email == email && !l.IsSuccessful && l.AttemptedAt > cutoff);
        }

        public async Task RecordLoginAttemptAsync(string email, bool isSuccessful, string? ipAddress, string? userAgent, string? userId)
        {
            var attempt = new LoginAttempt
            {
                Email = email,
                IsSuccessful = isSuccessful,
                IpAddress = ipAddress,
                UserAgent = userAgent,
                UserId = userId,
                AttemptedAt = DateTime.UtcNow
            };

            _context.LoginAttempts.Add(attempt);
            await _context.SaveChangesAsync();
        }

        public async Task ClearFailedAttemptsAsync(string email)
        {
            var cutoff = DateTime.UtcNow.AddMinutes(-LockoutMinutes);
            var attempts = await _context.LoginAttempts
                .Where(l => l.Email == email && !l.IsSuccessful && l.AttemptedAt > cutoff)
                .ToListAsync();

            _context.LoginAttempts.RemoveRange(attempts);
            await _context.SaveChangesAsync();
        }

        public async Task<string> GeneratePasswordResetTokenAsync(string userId)
        {
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

            var resetToken = new PasswordResetToken
            {
                UserId = userId,
                Token = token,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddMinutes(ResetTokenExpiryMinutes)
            };

            _context.PasswordResetTokens.Add(resetToken);
            await _context.SaveChangesAsync();

            return token;
        }

        public async Task<bool> ValidatePasswordResetTokenAsync(string userId, string token)
        {
            return await _context.PasswordResetTokens.AnyAsync(t =>
                t.UserId == userId &&
                t.Token == token &&
                !t.IsUsed &&
                t.ExpiresAt > DateTime.UtcNow);
        }

        public async Task<bool> ResetPasswordAsync(string userId, string token, string newPassword)
        {
            var resetToken = await _context.PasswordResetTokens.FirstOrDefaultAsync(t =>
                t.UserId == userId &&
                t.Token == token &&
                !t.IsUsed &&
                t.ExpiresAt > DateTime.UtcNow);

            if (resetToken == null) return false;

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return false;

            if (await IsPasswordReusedAsync(userId, newPassword)) return false;

            user.PasswordHash = _passwordHasher.HashPassword(user, newPassword);
            resetToken.IsUsed = true;
            await AddPasswordHistoryAsync(userId, user.PasswordHash);

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> IsPasswordReusedAsync(string userId, string newPassword)
        {
            var user = await _context.Users.FindAsync(userId);
            if (user == null) return false;

            var history = await _context.PasswordHistories
                .Where(p => p.UserId == userId)
                .OrderByDescending(p => p.CreatedAt)
                .Take(PasswordHistoryCount)
                .ToListAsync();

            foreach (var entry in history)
            {
                var result = _passwordHasher.VerifyHashedPassword(user, entry.PasswordHash, newPassword);
                if (result == PasswordVerificationResult.Success)
                    return true;
            }

            return false;
        }

        private async Task AddPasswordHistoryAsync(string userId, string passwordHash)
        {
            _context.PasswordHistories.Add(new PasswordHistory
            {
                UserId = userId,
                PasswordHash = passwordHash,
                CreatedAt = DateTime.UtcNow
            });

            var overflow = await _context.PasswordHistories
                .Where(p => p.UserId == userId)
                .OrderByDescending(p => p.CreatedAt)
                .Skip(PasswordHistoryCount)
                .ToListAsync();
            _context.PasswordHistories.RemoveRange(overflow);
        }

        public async Task<string> GenerateEmailVerificationOtpAsync(string userId)
        {
            var otp = RandomNumberGenerator.GetInt32(100000, 999999).ToString();

            var verificationToken = new EmailVerificationToken
            {
                UserId = userId,
                OtpCode = otp,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddMinutes(OtpExpiryMinutes)
            };

            _context.EmailVerificationTokens.Add(verificationToken);
            await _context.SaveChangesAsync();

            return otp;
        }

        public async Task<bool> VerifyEmailOtpAsync(string userId, string otpCode)
        {
            var token = await _context.EmailVerificationTokens.FirstOrDefaultAsync(t =>
                t.UserId == userId &&
                t.OtpCode == otpCode &&
                !t.IsUsed &&
                t.ExpiresAt > DateTime.UtcNow);

            if (token == null) return false;

            var user = await _context.Users.FindAsync(userId);
            if (user == null) return false;

            user.EmailConfirmed = true;
            token.IsUsed = true;

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<string> GenerateTwoFactorCodeAsync(string userId)
        {
            var code = RandomNumberGenerator.GetInt32(100000, 999999).ToString();

            var twoFactorToken = new TwoFactorToken
            {
                UserId = userId,
                Code = code,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddMinutes(5)
            };

            _context.TwoFactorTokens.Add(twoFactorToken);
            await _context.SaveChangesAsync();

            return code;
        }

        public async Task<bool> VerifyTwoFactorCodeAsync(string userId, string code)
        {
            var token = await _context.TwoFactorTokens.FirstOrDefaultAsync(t =>
                t.UserId == userId &&
                t.Code == code &&
                !t.IsUsed &&
                t.ExpiresAt > DateTime.UtcNow);

            if (token == null) return false;

            token.IsUsed = true;
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
