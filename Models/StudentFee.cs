
using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class StudentFee
    {
        public int Id { get; set; }

        public int StudentId { get; set; }

        public Student? Student { get; set; }

        public int FeeStructureId { get; set; }

        public FeeStructure? FeeStructure { get; set; }

        public decimal TotalAmount { get; set; }

        public decimal PaidAmount { get; set; }

        public decimal BalanceAmount { get; set; }

        public DateTime DueDate { get; set; }

        [StringLength(30)]
        public string Status { get; set; } = "Pending";

        public ICollection<Payment> Payments { get; set; }
            = new List<Payment>();
    }
}
