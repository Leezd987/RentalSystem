using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RentalSys.Models.Entities
{
    public enum OrderStatus
    {
        Pending,
        Confirmed,
        Cancelled,
        Completed,
        Rejected
    }

    public enum OrderPaymentStatus
    {
        Unpaid,
        Paid,
        Failed,
        Refunded
    }

    public class Order
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [StringLength(30)]
        public string OrderNumber { get; set; } = string.Empty;

        [Required]
        public string TenantId { get; set; } = string.Empty;

        [ForeignKey("TenantId")]
        [ValidateNever]
        public RentalSys.Models.ApplicationUser Tenant { get; set; } = null!;

        [Required]
        public int PropertyId { get; set; }

        [ForeignKey("PropertyId")]
        [ValidateNever]
        public Property Property { get; set; } = null!;

        public int? ShippingAddressId { get; set; }

        [ForeignKey("ShippingAddressId")]
        public ShippingAddress? ShippingAddress { get; set; }

        [Required(ErrorMessage = "Start date is required")]
        public DateTime StartDate { get; set; }

        [Required(ErrorMessage = "End date is required")]
        public DateTime EndDate { get; set; }

        [Range(1, 9999)]
        public int Units { get; set; } = 1;

        [Column(TypeName = "decimal(18,2)")]
        public decimal UnitPrice { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal SubTotal { get; set; }

        /// <summary>
        /// Tax rate applied at the time of booking (e.g. 0.06 = 6%). Stored per-order
        /// so historical bookings keep the rate that was in effect when they were made.
        /// </summary>
        [Column(TypeName = "decimal(5,4)")]
        public decimal TaxRate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TaxAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalAmount { get; set; }

        public OrderStatus Status { get; set; } = OrderStatus.Pending;
        public OrderPaymentStatus PaymentStatus { get; set; } = OrderPaymentStatus.Unpaid;

        [StringLength(200)]
        public string? StripePaymentIntentId { get; set; }

        [StringLength(500)]
        public string? Notes { get; set; }

        [StringLength(500)]
        public string? CancellationReason { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public DateTime UpdatedAt { get; set; } = DateTime.Now;
        public DateTime? CancelledAt { get; set; }

        public List<OrderStatusHistory> StatusHistory { get; set; } = new List<OrderStatusHistory>();
        public List<Payment> Payments { get; set; } = new List<Payment>();
    }
}
