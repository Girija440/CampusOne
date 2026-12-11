
using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class Mark
    {
        public int Id { get; set; }

        public int StudentId { get; set; }

        public Student? Student { get; set; }

        public int ExamSubjectId { get; set; }

        public ExamSubject? ExamSubject { get; set; }

        public decimal ObtainedMarks { get; set; }

        [StringLength(5)]
        public string? Grade { get; set; }

        [StringLength(300)]
        public string? Remarks { get; set; }

        [Required]
        [StringLength(30)]
        public string Status { get; set; } = "Draft";

        [StringLength(450)]
        public string? EnteredByUserId { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
