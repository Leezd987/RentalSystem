using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RentalSys.Data;
using RentalSys.Models.Entities;
using RentalSys.Services;
using Stripe;

namespace RentalSys.Controllers
{
    [Route("Payments")]
    public class PaymentsController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IStripePaymentService _stripeService;
        private readonly IOrderService _orderService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<PaymentsController> _logger;

        public PaymentsController(
            ApplicationDbContext context,
            IStripePaymentService stripeService,
            IOrderService orderService,
            IConfiguration configuration,
            ILogger<PaymentsController> logger)
        {
            _context = context;
            _stripeService = stripeService;
            _orderService = orderService;
            _configuration = configuration;
            _logger = logger;
        }

        [HttpPost("CreateIntent/{orderId:int}")]
        public async Task<IActionResult> CreateIntent(int orderId)
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId);
            if (order == null) return NotFound();

            if (order.PaymentStatus == OrderPaymentStatus.Paid)
            {
                return BadRequest(new { error = "Order is already paid." });
            }

            var result = await _stripeService.CreatePaymentIntentAsync(
                 order.TotalAmount, "myr", $"RentalSys Order #{order.OrderNumber}", order.Id);

            order.StripePaymentIntentId = result.PaymentIntentId;
            await _context.SaveChangesAsync();

            _context.Payments.Add(new Payment
            {
                OrderId = order.Id,
                Amount = order.TotalAmount,
                Currency = "myr",
                StripePaymentIntentId = result.PaymentIntentId,
                Status = PaymentTransactionStatus.Pending,
                CreatedAt = DateTime.UtcNow
            });
            await _context.SaveChangesAsync();

            return Json(new { clientSecret = result.ClientSecret });
        }

        [HttpGet("Success/{orderId:int}")]
        public async Task<IActionResult> Success(int orderId)
        {
            var order = await _context.Orders.FirstOrDefaultAsync(o => o.Id == orderId);
            if (order == null || string.IsNullOrEmpty(order.StripePaymentIntentId))
            {
                return NotFound();
            }

            var succeeded = await _stripeService.ConfirmPaymentIntentSucceededAsync(order.StripePaymentIntentId);
            if (succeeded)
            {
                var payment = await _context.Payments
                    .FirstOrDefaultAsync(p => p.StripePaymentIntentId == order.StripePaymentIntentId);
                if (payment != null)
                {
                    payment.Status = PaymentTransactionStatus.Succeeded;
                    payment.PaidAt = DateTime.UtcNow;
                    await _context.SaveChangesAsync();
                }

                await _orderService.MarkOrderPaidAsync(order.Id, order.StripePaymentIntentId);
            }

            return RedirectToAction("Details", "Orders", new { id = orderId });
        }

        [HttpPost("Webhook")]
        [IgnoreAntiforgeryToken]
        public async Task<IActionResult> Webhook()
        {
            var json = await new StreamReader(Request.Body).ReadToEndAsync();
            var webhookSecret = _configuration["Stripe:WebhookSecret"];

            try
            {
                var stripeEvent = string.IsNullOrWhiteSpace(webhookSecret)
                    ? EventUtility.ParseEvent(json)
                    : EventUtility.ConstructEvent(json, Request.Headers["Stripe-Signature"], webhookSecret);

                if (stripeEvent.Type == "payment_intent.succeeded")
                {
                    if (stripeEvent.Data.Object is PaymentIntent intent)
                    {
                        var order = await _context.Orders.FirstOrDefaultAsync(o => o.StripePaymentIntentId == intent.Id);
                        if (order != null && order.PaymentStatus != OrderPaymentStatus.Paid)
                        {
                            var payment = await _context.Payments.FirstOrDefaultAsync(p => p.StripePaymentIntentId == intent.Id);
                            if (payment != null)
                            {
                                payment.Status = PaymentTransactionStatus.Succeeded;
                                payment.PaidAt = DateTime.UtcNow;
                                await _context.SaveChangesAsync();
                            }
                            await _orderService.MarkOrderPaidAsync(order.Id, intent.Id);
                        }
                    }
                }
                else if (stripeEvent.Type == "payment_intent.payment_failed")
                {
                    if (stripeEvent.Data.Object is PaymentIntent intent)
                    {
                        var payment = await _context.Payments.FirstOrDefaultAsync(p => p.StripePaymentIntentId == intent.Id);
                        if (payment != null)
                        {
                            payment.Status = PaymentTransactionStatus.Failed;
                            payment.FailureReason = intent.LastPaymentError?.Message;
                            await _context.SaveChangesAsync();
                        }
                    }
                }

                return Ok();
            }
            catch (StripeException ex)
            {
                _logger.LogError(ex, "Stripe webhook signature verification failed.");
                return BadRequest();
            }
        }
    }
}