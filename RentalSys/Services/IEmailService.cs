using RentalSys.Models.Entities;

namespace RentalSys.Services
{
    public interface IEmailService
    {
        Task SendEmailAsync(string toEmail, string subject, string htmlBody);
        Task SendOrderReceiptAsync(Order order);
    }
}
