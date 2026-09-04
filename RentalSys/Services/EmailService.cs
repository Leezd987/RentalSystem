using RentalSys.Models.Entities;
using SendGrid;
using SendGrid.Helpers.Mail;
using System.Net.Mail;

namespace RentalSys.Services
{
    /// <summary>
    /// Sends email via SendGrid. Requires SendGrid:ApiKey (and optionally
    /// SendGrid:FromEmail / SendGrid:FromName) in configuration.
    /// If no key is configured, emails are skipped (logged, not thrown).
    /// </summary>
    public class EmailService : IEmailService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmailService> _logger;

        public EmailService(IConfiguration configuration, ILogger<EmailService> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        public async Task SendEmailAsync(string toEmail, string subject, string htmlBody)
        {
            var apiKey = _configuration["SendGrid:ApiKey"];
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                _logger.LogWarning("SendGrid API key is not configured. Skipping email to {ToEmail}.", toEmail);
                return;
            }

            var fromEmail = _configuration["SendGrid:FromEmail"] ?? "no-reply@rentalsys.com";
            var fromName = _configuration["SendGrid:FromName"] ?? "RentalSys";

            var client = new SendGridClient(apiKey);
            var from = new EmailAddress(fromEmail, fromName);
            var to = new EmailAddress(toEmail);
            var msg = MailHelper.CreateSingleEmail(from, to, subject, plainTextContent: null, htmlContent: htmlBody);

            var response = await client.SendEmailAsync(msg);
            if ((int)response.StatusCode >= 400)
            {
                var body = await response.Body.ReadAsStringAsync();
                _logger.LogError("SendGrid email failed ({StatusCode}): {Body}", response.StatusCode, body);
            }
        }

        public async Task SendOrderReceiptAsync(Order order)
        {
            var subject = $"Booking Confirmation - Order #{order.OrderNumber}";
            var html = $@"
                <h2>Thank you for your booking!</h2>
                <p>Order Number: <strong>{order.OrderNumber}</strong></p>
                <p>Property: {order.Property?.Title}</p>
                <p>Period: {order.StartDate:d} - {order.EndDate:d}</p>
                <p>Subtotal: {order.SubTotal:C}</p>
                <p>Tax ({order.TaxRate:P0}): {order.TaxAmount:C}</p>
                <p>Total Amount: {order.TotalAmount:C}</p>
                <p>Status: {order.Status}</p>
                <p>We'll text/email you again if the status of your booking changes.</p>";

            var toEmail = order.Tenant?.Email;
            if (!string.IsNullOrWhiteSpace(toEmail))
            {
                await SendEmailAsync(toEmail, subject, html);
            }
            else
            {
                _logger.LogWarning("Order #{OrderNumber} has no tenant email on file; skipped e-receipt.", order.OrderNumber);
            }
        }
    }
}