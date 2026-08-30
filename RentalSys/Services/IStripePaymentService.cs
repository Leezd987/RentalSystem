namespace RentalSys.Services
{
    public class PaymentIntentResult
    {
        public string ClientSecret { get; set; } = string.Empty;
        public string PaymentIntentId { get; set; } = string.Empty;
    }

    public interface IStripePaymentService
    {
        Task<PaymentIntentResult> CreatePaymentIntentAsync(decimal amount, string currency, string description, int orderId);
        Task<bool> ConfirmPaymentIntentSucceededAsync(string paymentIntentId);
        Task<bool> RefundPaymentAsync(string paymentIntentId);
    }
}