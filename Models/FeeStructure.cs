
using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class FeeStructure
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string FeeName { get; set; } = string.Empty;

        public int AcademicYearId { get; set; }

        public AcademicYear? AcademicYear { get; set; }

        public int AcademicClassId { get; set; }

        public AcademicClass? AcademicClass { get; set; }

        public decimal Amount { get; set; }

        public DateTime DueDate { get; set; }

        [StringLength(300)]
        public string? Description { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
