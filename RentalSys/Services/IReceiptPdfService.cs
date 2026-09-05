using RentalSys.Models.Entities;

namespace RentalSys.Services
{
    public interface IReceiptPdfService
    {
        byte[] GenerateReceipt(Order order);
    }
}