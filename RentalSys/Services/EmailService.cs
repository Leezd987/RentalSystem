using System.Net;
using System.Net.Mail;
using RentalSys.Models.Entities;

namespace RentalSys.Services
{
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
            var host = _configuration["Smtp:Host"];
            var port = int.TryParse(_configuration["Smtp:Port"], out var p) ? p : 587;
            var username = _configuration["Smtp:Username"];
            var password = _configuration["Smtp:Password"];
            var fromEmail = _configuration["Smtp:FromEmail"] ?? "no-reply@rentalsys.com";
            var fromName = _configuration["Smtp:FromName"] ?? "RentalSys";
            var enableSsl = bool.TryParse(_configuration["Smtp:EnableSsl"], out var ssl) ? ssl : true;

            if (string.IsNullOrWhiteSpace(host) || string.IsNullOrWhiteSpace(username))
            {
                _logger.LogWarning("SMTP is not configured. Skipping email to {ToEmail}. Subject: {Subject}", toEmail, subject);
                return;
            }

            try
            {
                using var client = new SmtpClient(host, port)
                {
                    Credentials = new NetworkCredential(username, password),
                    EnableSsl = enableSsl
                };

                var message = new MailMessage
                {
                    From = new MailAddress(fromEmail, fromName),
                    Subject = subject,
                    Body = htmlBody,
                    IsBodyHtml = true
                };
                message.To.Add(toEmail);

                await client.SendMailAsync(message);
                _logger.LogInformation("Email sent to {ToEmail}: {Subject}", toEmail, subject);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to send email to {ToEmail}", toEmail);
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
                <p>We'll email you again if the status of your booking changes.</p>";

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
