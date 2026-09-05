using RentalSys.Models;
using RentalSys.Models.Entities;

namespace RentalSys.Services
{
    public interface IAuthService
    {
        Task<ApplicationUser?> GetByEmailAsync(string email);
        Task<ApplicationUser?> GetByIdAsync(string id);
        Task<ApplicationUser?> GetByUserNameAsync(string userName);
        Task<bool> EmailExistsAsync(string email);
        Task<bool> UserNameExistsAsync(string userName);
        Task<ApplicationUser> RegisterAsync(string userName, string email, string password, string firstName, string lastName, string userType);
        Task<bool> ValidatePasswordAsync(ApplicationUser user, string password);
        Task<List<ApplicationRole>> GetUserRolesAsync(ApplicationUser user);
        Task SignInAsync(HttpContext httpContext, ApplicationUser user, bool isPersistent);
        Task SignOutAsync(HttpContext httpContext);
        Task<int> GetFailedLoginCountAsync(string email);
        Task RecordLoginAttemptAsync(string email, bool isSuccessful, string? ipAddress, string? userAgent, string? userId);
        Task ClearFailedAttemptsAsync(string email);
        Task<string> GeneratePasswordResetTokenAsync(string userId);
        Task<bool> ValidatePasswordResetTokenAsync(string userId, string token);
        Task<bool> ResetPasswordAsync(string userId, string token, string newPassword);
        Task<bool> IsPasswordReusedAsync(string userId, string newPassword);
        Task<string> GenerateEmailVerificationOtpAsync(string userId);
        Task<bool> VerifyEmailOtpAsync(string userId, string otpCode);
        Task<string> GenerateTwoFactorCodeAsync(string userId);
        Task<bool> VerifyTwoFactorCodeAsync(string userId, string code);
    }
}
