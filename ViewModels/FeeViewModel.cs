using System.ComponentModel.DataAnnotations;

namespace CampusOne.ViewModels
{
    public class FeeViewModel
    {
        public int Id { get; set; }

        [Required]
        public string FeeName { get; set; } = string.Empty;

        [Required]
        public int AcademicYearId { get; set; }

        [Required]
        public int AcademicClassId { get; set; }

        [Range(typeof(decimal), "0.01", "999999999")]
        public decimal Amount { get; set; }

        [DataType(DataType.Date)]
        public DateTime DueDate { get; set; }

        public string? Description { get; set; }

        public bool IsActive { get; set; } = true;

        public int StudentId { get; set; }

        public string? StudentName { get; set; }

        public decimal TotalAmount { get; set; }

        public decimal PaidAmount { get; set; }

        public decimal BalanceAmount { get; set; }

        public string? PaymentStatus { get; set; }
    }
}