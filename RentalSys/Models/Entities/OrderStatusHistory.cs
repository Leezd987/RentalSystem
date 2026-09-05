using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace RentalSys.Models.Entities
{
    public class OrderStatusHistory
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int OrderId { get; set; }

        [ForeignKey("OrderId")]
        [ValidateNever]
        public Order Order { get; set; } = null!;

        public OrderStatus OldStatus { get; set; }
        public OrderStatus NewStatus { get; set; }

        public string? ChangedByUserId { get; set; }

        [ForeignKey("ChangedByUserId")]
        public RentalSys.Models.ApplicationUser? ChangedByUser { get; set; }

        [StringLength(500)]
        public string? Notes { get; set; }

        public DateTime ChangedAt { get; set; } = DateTime.Now;
    }
}