using RentalSys.Models;

namespace RentalSys.Services
{
    public interface IUserService
    {
        Task<ApplicationUser?> GetByIdAsync(string id);
        Task<ApplicationUser?> GetByEmailAsync(string email);
        Task<List<ApplicationUser>> GetAllAsync();
        Task<(List<ApplicationUser> Users, int TotalCount)> SearchAsync(string? search, string? role, string? status, string? sortBy, int page, int pageSize);
        Task<ApplicationUser> CreateAsync(string userName, string email, string password, string firstName, string lastName, string phoneNumber, string userType, bool emailConfirmed);
        Task<bool> UpdateAsync(string id, string firstName, string lastName, string email, string phoneNumber, string userType);
        Task<bool> DeleteAsync(string id);
        Task<bool> BlockUnblockAsync(string id, bool block);
        Task<bool> ChangePasswordAsync(string id, string newPassword);
        Task<bool> IsPasswordReusedAsync(string id, string newPassword);
        Task<bool> UpdateProfileAsync(string id, string firstName, string lastName, string phoneNumber, DateTime? dateOfBirth);
        Task<bool> UpdateProfilePhotoAsync(string id, string photoPath);
        Task<List<ApplicationUser>> GetByRoleAsync(string role);
        Task<int> GetCountByRoleAsync(string role);
        Task<int> GetTotalCountAsync();
    }
}
