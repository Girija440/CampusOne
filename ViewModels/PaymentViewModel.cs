using System.ComponentModel.DataAnnotations;

namespace CampusOne.ViewModels
{
    public class PaymentViewModel
    {
        public int Id { get; set; }

        [Required]
        public int StudentFeeId { get; set; }

        public int StudentId { get; set; }

        public string? StudentName { get; set; }

        public string? StudentAdmissionNumber { get; set; }

        public string? ClassName { get; set; }

        public string? FeeName { get; set; }

        [Range(typeof(decimal), "0.01", "999999999")]
        public decimal Amount { get; set; }

        [Required]
        public string PaymentMethod { get; set; } = string.Empty;

        [StringLength(50)]
        public string? TransactionReference { get; set; }

        [StringLength(40)]
        public string? ReceiptNumber { get; set; }

        public string PaymentStatus { get; set; } = "Pending";

        public DateTime PaymentDate { get; set; }

        [StringLength(500)]
        public string? Notes { get; set; }

        public string? RecordedByUserId { get; set; }
    }
}