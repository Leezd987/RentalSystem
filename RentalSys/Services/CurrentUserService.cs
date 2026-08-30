namespace RentalSys.Services
{
    /// <summary>
    /// TEMPORARY implementation. Reads "who is logged in" from Session,
    /// set via DevAuthController, since real login/session handling is
    /// still being built by another teammate. Falls back to a test tenant
    /// (User Id = 1) if nothing is set.
    ///
    /// TODO (auth team): once real login exists, replace the body of this
    /// class with logic that reads the logged-in user from HttpContext.User /
    /// your session mechanism. ICurrentUserService itself should not need to change.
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

        public int GetCurrentUserId()
        {
            var session = _httpContextAccessor.HttpContext?.Session;
            var id = session?.GetInt32(SessionUserIdKey);
            return id ?? 1;
        }

        public bool IsAdmin()
        {
            var session = _httpContextAccessor.HttpContext?.Session;
            var role = session?.GetString(SessionUserRoleKey);
            return string.Equals(role, "Admin", StringComparison.OrdinalIgnoreCase);
        }
    }
}
