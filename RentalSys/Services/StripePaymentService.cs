using Stripe;

namespace RentalSys.Services
{
    /// <summary>
    /// Wraps the Stripe.net SDK. Requires Stripe:SecretKey / Stripe:PublishableKey
    /// / Stripe:WebhookSecret in configuration. Get test keys from
    /// https://dashboard.stripe.com/test/apikeys
    /// </summary>
    public class StripePaymentService : IStripePaymentService
    {
        public StripePaymentService(IConfiguration configuration)
        {
            StripeConfiguration.ApiKey = configuration["Stripe:SecretKey"];
        }

        public async Task<PaymentIntentResult> CreatePaymentIntentAsync(decimal amount, string currency, string description, int orderId)
        {
            var options = new PaymentIntentCreateOptions
            {
                Amount = (long)Math.Round(amount * 100, MidpointRounding.AwayFromZero),
                Currency = currency,
                Description = description,
                Metadata = new Dictionary<string, string>
                {
                    { "OrderId", orderId.ToString() }
                },
                AutomaticPaymentMethods = new PaymentIntentAutomaticPaymentMethodsOptions
                {
                    Enabled = true
                }
            };

            var service = new PaymentIntentService();
            var intent = await service.CreateAsync(options);

            return new PaymentIntentResult
            {
                ClientSecret = intent.ClientSecret,
                PaymentIntentId = intent.Id
            };
        }

        public async Task<bool> ConfirmPaymentIntentSucceededAsync(string paymentIntentId)
        {
            var service = new PaymentIntentService();
            var intent = await service.GetAsync(paymentIntentId);
            return intent.Status == "succeeded";
        }

        public async Task<bool> RefundPaymentAsync(string paymentIntentId)
        {
            var refundService = new RefundService();
            var refund = await refundService.CreateAsync(new RefundCreateOptions
            {
                PaymentIntent = paymentIntentId
            });
            return refund.Status == "succeeded";
        }
    }
}
