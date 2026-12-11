
using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class Exam
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string ExamName { get; set; } = string.Empty;

        public int AcademicYearId { get; set; }

        public AcademicYear? AcademicYear { get; set; }

        public int AcademicClassId { get; set; }

        public AcademicClass? AcademicClass { get; set; }

        public int? AcademicGroupId { get; set; }

        public AcademicGroup? AcademicGroup { get; set; }

        public int? SectionId { get; set; }

        public Section? Section { get; set; }

        [Required]
        [StringLength(50)]
        public string ExamType { get; set; } = "Regular";

        public DateTime StartDate { get; set; }

        public DateTime EndDate { get; set; }

        [StringLength(30)]
        public string Status { get; set; } = "Scheduled";

        public bool IsPublished { get; set; } = false;

        public bool AreResultsPublished { get; set; } = false;

        public ICollection<ExamSubject> ExamSubjects { get; set; }
            = new List<ExamSubject>();
    }
}
