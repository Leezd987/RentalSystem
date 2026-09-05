using Microsoft.EntityFrameworkCore;
using RentalSys.Data;
using RentalSys.Models.Entities;

namespace RentalSys.Services
{
    public class OrderService : IOrderService
    {
        private readonly ApplicationDbContext _context;
        private readonly ISmsService _smsService;
        private readonly IEmailService _emailService;
        private readonly IConfiguration _configuration;

        public OrderService(ApplicationDbContext context, ISmsService smsService, IEmailService emailService, IConfiguration configuration)
        {
            _context = context;
            _smsService = smsService;
            _emailService = emailService;
            _configuration = configuration;
        }

        /// <summary>
        /// Current tax/GST rate (e.g. 0.06 = 6%), read from configuration ("Tax:Rate").
        /// Falls back to 0 if not configured, so tax is simply skipped rather than erroring.
        /// </summary>
        private decimal GetTaxRate()
        {
            var raw = _configuration["Tax:Rate"];
            return decimal.TryParse(raw, System.Globalization.NumberStyles.Any,
                System.Globalization.CultureInfo.InvariantCulture, out var rate) ? rate : 0m;
        }

        public async Task<(bool Success, string? ErrorMessage, Order? Order)> CreateOrderAsync(CheckoutRequest request)
        {
            if (request.EndDate <= request.StartDate)
            {
                return (false, "End date must be after start date.", null);
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();

            var property = await _context.Properties.FirstOrDefaultAsync(p => p.Id == request.PropertyId);
            if (property == null)
            {
                return (false, "Property not found.", null);
            }

            if (property.AvailableUnits < request.Units)
            {
                return (false, $"Only {property.AvailableUnits} unit(s) available for this property.", null);
            }

            var address = await _context.ShippingAddresses
                .FirstOrDefaultAsync(a => a.Id == request.ShippingAddressId && a.UserId == request.TenantId);
            if (address == null)
            {
                return (false, "Shipping address not found for this user.", null);
            }

            // PRODUCT STOCK DEDUCTION - deduct units after booking
            property.AvailableUnits -= request.Units;
            if (property.AvailableUnits == 0)
            {
                property.Status = PropertyStatus.Reserved;
            }
            property.UpdatedAt = DateTime.Now;

            var days = Math.Max(1, (request.EndDate.Date - request.StartDate.Date).Days);
            var subTotal = property.Price * request.Units * days;

            var taxRateFraction = _configuration.GetValue<decimal>("Tax:Rate", 0m);
            var taxAmount = Math.Round(subTotal * taxRateFraction, 2);
            var totalAmount = subTotal + taxAmount;
            var taxRatePercent = taxRateFraction * 100m;

            var order = new Order
            {
                OrderNumber = GenerateOrderNumber(),
                TenantId = request.TenantId,
                PropertyId = property.Id,
                ShippingAddressId = address.Id,
                StartDate = request.StartDate,
                EndDate = request.EndDate,
                Units = request.Units,
                UnitPrice = property.Price,
                SubTotal = subTotal,
                TaxRate = taxRatePercent,
                TaxAmount = taxAmount,
                TotalAmount = totalAmount,
                Status = OrderStatus.Pending,
                PaymentStatus = OrderPaymentStatus.Unpaid,
                Notes = request.Notes,
                CreatedAt = DateTime.Now,
                UpdatedAt = DateTime.Now
            };

            _context.Orders.Add(order);
            await _context.SaveChangesAsync();

            _context.OrderStatusHistories.Add(new OrderStatusHistory
            {
                OrderId = order.Id,
                OldStatus = OrderStatus.Pending,
                NewStatus = OrderStatus.Pending,
                ChangedByUserId = request.TenantId,
                Notes = "Order created at checkout.",
                ChangedAt = DateTime.Now
            });
            await _context.SaveChangesAsync();

            await transaction.CommitAsync();

            var fullOrder = await _context.Orders
                .Include(o => o.Tenant)
                .Include(o => o.Property)
                .FirstAsync(o => o.Id == order.Id);

            // SMS NOTIFICATION - SMS when booking created
            if (!string.IsNullOrWhiteSpace(fullOrder.Tenant.PhoneNumber))
            {
                await _smsService.SendSmsAsync(fullOrder.Tenant.PhoneNumber,
                    $"Booking created! Order #{fullOrder.OrderNumber} for {fullOrder.Property.Title} is pending confirmation.");
            }

            return (true, null, fullOrder);
        }

        public async Task<bool> CancelOrderAsync(int orderId, string requestingUserId, string reason)
        {
            var order = await _context.Orders
                .Include(o => o.Property)
                .FirstOrDefaultAsync(o => o.Id == orderId);

            if (order == null) return false;
            if (order.TenantId != requestingUserId) return false;
            if (order.Status != OrderStatus.Pending) return false;

            var oldStatus = order.Status;
            order.Status = OrderStatus.Cancelled;
            order.CancelledAt = DateTime.Now;
            order.CancellationReason = reason;
            order.UpdatedAt = DateTime.Now;

            var property = order.Property;
            property.AvailableUnits += order.Units;
            if (property.Status == PropertyStatus.Reserved && property.AvailableUnits > 0)
            {
                property.Status = PropertyStatus.Available;
            }
            property.UpdatedAt = DateTime.Now;

            _context.OrderStatusHistories.Add(new OrderStatusHistory
            {
                OrderId = order.Id,
                OldStatus = oldStatus,
                NewStatus = OrderStatus.Cancelled,
                ChangedByUserId = requestingUserId,
                Notes = $"Cancelled by tenant: {reason}",
                ChangedAt = DateTime.Now
            });

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> UpdateStatusAsync(int orderId, OrderStatus newStatus, string changedByUserId, string? notes)
        {
            var order = await _context.Orders
                .Include(o => o.Tenant)
                .Include(o => o.Property)
                .FirstOrDefaultAsync(o => o.Id == orderId);

            if (order == null) return false;

            var oldStatus = order.Status;
            if (oldStatus == newStatus) return true;

            order.Status = newStatus;
            order.UpdatedAt = DateTime.Now;

            if ((newStatus == OrderStatus.Cancelled || newStatus == OrderStatus.Rejected) &&
                oldStatus != OrderStatus.Cancelled && oldStatus != OrderStatus.Rejected)
            {
                order.Property.AvailableUnits += order.Units;
                if (order.Property.Status == PropertyStatus.Reserved && order.Property.AvailableUnits > 0)
                {
                    order.Property.Status = PropertyStatus.Available;
                }
                order.Property.UpdatedAt = DateTime.Now;
            }

            _context.OrderStatusHistories.Add(new OrderStatusHistory
            {
                OrderId = order.Id,
                OldStatus = oldStatus,
                NewStatus = newStatus,
                ChangedByUserId = changedByUserId,
                Notes = notes,
                ChangedAt = DateTime.Now
            });

            await _context.SaveChangesAsync();

            // SMS NOTIFICATION - Notify tenant of status change
            if (!string.IsNullOrWhiteSpace(order.Tenant.PhoneNumber))
            {
                await _smsService.SendSmsAsync(order.Tenant.PhoneNumber,
                    $"Booking update: Order #{order.OrderNumber} status changed to {newStatus}.");
            }

            return true;
        }

        public async Task MarkOrderPaidAsync(int orderId, string paymentIntentId)
        {
            var order = await _context.Orders
                .Include(o => o.Tenant)
                .Include(o => o.Property)
                .FirstOrDefaultAsync(o => o.Id == orderId);

            if (order == null) return;

            order.PaymentStatus = OrderPaymentStatus.Paid;
            order.StripePaymentIntentId = paymentIntentId;
            if (order.Status == OrderStatus.Pending)
            {
                order.Status = OrderStatus.Confirmed;
            }
            order.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            // EMAIL NOTIFICATION - Send e-receipt confirmation
            await _emailService.SendOrderReceiptAsync(order);
        }

        private static string GenerateOrderNumber()
        {
            return $"ORD-{DateTime.Now:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpper()}";
        }
    }
}