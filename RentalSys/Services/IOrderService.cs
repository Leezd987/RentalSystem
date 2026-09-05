using RentalSys.Models.Entities;

namespace RentalSys.Services
{
    public class CheckoutRequest
    {
        public int PropertyId { get; set; }
        public string TenantId { get; set; } = string.Empty;
        public int ShippingAddressId { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int Units { get; set; } = 1;
        public string? Notes { get; set; }
    }

    public interface IOrderService
    {
        Task<(bool Success, string? ErrorMessage, Order? Order)> CreateOrderAsync(CheckoutRequest request);
        Task<bool> CancelOrderAsync(int orderId, string requestingUserId, string reason);
        Task<bool> UpdateStatusAsync(int orderId, OrderStatus newStatus, string changedByUserId, string? notes);
        Task MarkOrderPaidAsync(int orderId, string paymentIntentId);
        Task<(bool Available, string? Message, int AvailableUnits)> CheckAvailabilityAsync(int propertyId, DateTime startDate, DateTime endDate, int units);
    }
}
