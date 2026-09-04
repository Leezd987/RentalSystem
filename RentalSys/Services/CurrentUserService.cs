using System.Security.Claims;

namespace RentalSys.Services
{
    /// <summary>
    /// Uses the real logged-in Identity user automatically once your teammate's
    /// login is live (reads the ClaimTypes.NameIdentifier claim + role claims).
    /// Until then, falls back to the dev "act as user" session set via /DevAuth.
    /// </summary>
    public class CurrentUserService : ICurrentUserService
    {
        public const string SessionUserIdKey = "DevCurrentUserId";
        public const string SessionUserRoleKey = "DevCurrentUserRole";

        private readonly IHttpContextAccessor _httpContextAccessor;

        public CurrentUserService(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public string GetCurrentUserId()
        {
            var httpContext = _httpContextAccessor.HttpContext;

            if (httpContext?.User?.Identity?.IsAuthenticated == true)
            {
                var id = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
                if (!string.IsNullOrEmpty(id)) return id;
            }

            return httpContext?.Session.GetString(SessionUserIdKey) ?? string.Empty;
        }

        public bool IsAdmin()
        {
            var httpContext = _httpContextAccessor.HttpContext;

            if (httpContext?.User?.Identity?.IsAuthenticated == true)
            {
                return httpContext.User.IsInRole("Admin");
            }

            var role = httpContext?.Session.GetString(SessionUserRoleKey);
            return string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase);
        }
    }
}