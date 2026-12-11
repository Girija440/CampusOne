
using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class Payment
    {
        public int Id { get; set; }

        public int StudentFeeId { get; set; }

        public StudentFee? StudentFee { get; set; }

        [Required]
        [StringLength(50)]
        public string TransactionReference { get; set; } = string.Empty;

        [StringLength(40)]
        public string? ReceiptNumber { get; set; }

        public decimal Amount { get; set; }

        [Required]
        [StringLength(30)]
        public string PaymentMethod { get; set; } = string.Empty;

        [Required]
        [StringLength(30)]
        public string PaymentStatus { get; set; } = "Pending";

        public DateTime PaymentDate { get; set; } = DateTime.UtcNow;

        [StringLength(500)]
        public string? Notes { get; set; }

        [StringLength(450)]
        public string? RecordedByUserId { get; set; }
    }
}
