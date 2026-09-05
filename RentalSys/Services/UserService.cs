using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RentalSys.Data;
using RentalSys.Models;
using RentalSys.Models.Entities;

namespace RentalSys.Services
{
    public class UserService : IUserService
    {
        private readonly ApplicationDbContext _context;
        private readonly PasswordHasher<ApplicationUser> _passwordHasher;
        private const int PasswordHistoryCount = 4;

        public UserService(ApplicationDbContext context)
        {
            _context = context;
            _passwordHasher = new PasswordHasher<ApplicationUser>();
        }

        public async Task<ApplicationUser?> GetByIdAsync(string id)
        {
            return await _context.Users.FindAsync(id);
        }

        public async Task<ApplicationUser?> GetByEmailAsync(string email)
        {
            return await _context.Users.FirstOrDefaultAsync(u => u.Email == email);
        }

        public async Task<List<ApplicationUser>> GetAllAsync()
        {
            return await _context.Users.OrderByDescending(u => u.CreatedAt).ToListAsync();
        }

        public async Task<(List<ApplicationUser> Users, int TotalCount)> SearchAsync(
            string? search, string? role, string? status, string? sortBy,
            int page, int pageSize)
        {
            var query = _context.Users.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                search = search.ToLower();
                query = query.Where(u =>
                    u.UserName.ToLower().Contains(search) ||
                    u.Email.ToLower().Contains(search) ||
                    (u.FirstName != null && u.FirstName.ToLower().Contains(search)) ||
                    (u.LastName != null && u.LastName.ToLower().Contains(search)));
            }

            if (!string.IsNullOrWhiteSpace(role))
            {
                query = query.Where(u => u.UserType == role);
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                if (status == "Blocked")
                    query = query.Where(u => u.IsBlocked);
                else if (status == "Active")
                    query = query.Where(u => !u.IsBlocked);
                else if (status == "Verified")
                    query = query.Where(u => u.EmailConfirmed);
                else if (status == "Unverified")
                    query = query.Where(u => !u.EmailConfirmed);
            }

            var totalCount = await query.CountAsync();

            query = sortBy?.ToLower() switch
            {
                "name" => query.OrderBy(u => u.LastName).ThenBy(u => u.FirstName),
                "name_desc" => query.OrderByDescending(u => u.LastName).ThenByDescending(u => u.FirstName),
                "email" => query.OrderBy(u => u.Email),
                "email_desc" => query.OrderByDescending(u => u.Email),
                "date_desc" => query.OrderByDescending(u => u.CreatedAt),
                "date" => query.OrderBy(u => u.CreatedAt),
                "role" => query.OrderBy(u => u.UserType),
                "role_desc" => query.OrderByDescending(u => u.UserType),
                _ => query.OrderByDescending(u => u.CreatedAt)
            };

            var users = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (users, totalCount);
        }

        public async Task<ApplicationUser> CreateAsync(
            string userName, string email, string password,
            string firstName, string lastName, string phoneNumber,
            string userType, bool emailConfirmed)
        {
            var user = new ApplicationUser
            {
                Id = Guid.NewGuid().ToString(),
                UserName = userName,
                Email = email,
                FirstName = firstName,
                LastName = lastName,
                PhoneNumber = phoneNumber,
                UserType = userType,
                EmailConfirmed = emailConfirmed,
                CreatedAt = DateTime.UtcNow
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

        public async Task<bool> UpdateAsync(
            string id, string firstName, string lastName,
            string email, string phoneNumber, string userType)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null) return false;

            user.FirstName = firstName;
            user.LastName = lastName;
            user.Email = email;
            user.PhoneNumber = phoneNumber;

            if (user.UserType != userType)
            {
                var oldUserRole = await _context.UserRoles
                    .FirstOrDefaultAsync(ur => ur.UserId == id);
                if (oldUserRole != null)
                    _context.UserRoles.Remove(oldUserRole);

                user.UserType = userType;
                var newRole = await _context.Roles.FirstOrDefaultAsync(r => r.Name == userType);
                if (newRole != null)
                {
                    _context.UserRoles.Add(new ApplicationUserRole
                    {
                        UserId = id,
                        RoleId = newRole.Id
                    });
                }
            }

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteAsync(string id)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null) return false;

            var roles = await _context.UserRoles.Where(ur => ur.UserId == id).ToListAsync();
            _context.UserRoles.RemoveRange(roles);

            _context.Users.Remove(user);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> BlockUnblockAsync(string id, bool block)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null) return false;

            user.IsBlocked = block;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> ChangePasswordAsync(string id, string newPassword)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null) return false;

            if (await IsPasswordReusedAsync(id, newPassword)) return false;

            user.PasswordHash = _passwordHasher.HashPassword(user, newPassword);
            await AddPasswordHistoryAsync(id, user.PasswordHash);
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> IsPasswordReusedAsync(string id, string newPassword)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null) return false;

            var history = await _context.PasswordHistories
                .Where(p => p.UserId == id)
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

        public async Task<bool> UpdateProfileAsync(string id, string firstName, string lastName, string phoneNumber, DateTime? dateOfBirth)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null) return false;

            user.FirstName = firstName;
            user.LastName = lastName;
            user.PhoneNumber = phoneNumber;
            user.DateOfBirth = dateOfBirth;

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> UpdateProfilePhotoAsync(string id, string photoPath)
        {
            var user = await _context.Users.FindAsync(id);
            if (user == null) return false;

            user.ProfilePhoto = photoPath;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<List<ApplicationUser>> GetByRoleAsync(string role)
        {
            return await _context.Users.Where(u => u.UserType == role).ToListAsync();
        }

        public async Task<int> GetCountByRoleAsync(string role)
        {
            return await _context.Users.CountAsync(u => u.UserType == role);
        }

        public async Task<int> GetTotalCountAsync()
        {
            return await _context.Users.CountAsync();
        }
    }
}
