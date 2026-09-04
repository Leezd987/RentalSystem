namespace RentalSys.Services
{
    /// <summary>
    /// Temporary abstraction for "who is the current user" until the team's
    /// authentication module is finished. Order/Booking code depends only on
    /// this interface, so swapping in real auth later means implementing this
    /// interface against the real login session 
    /// </summary>
    public interface ICurrentUserService
    {
        string GetCurrentUserId();
        bool IsAdmin();
    }
}
