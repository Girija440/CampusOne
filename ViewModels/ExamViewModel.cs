using System.ComponentModel.DataAnnotations;

namespace CampusOne.ViewModels
{
    public class ExamViewModel
    {
        public int Id { get; set; }

        [Required]
        public string ExamName { get; set; } = string.Empty;

        [Required]
        public int AcademicYearId { get; set; }

        [Required]
        public int AcademicClassId { get; set; }

        [DataType(DataType.Date)]
        public DateTime StartDate { get; set; }

        [DataType(DataType.Date)]
        public DateTime EndDate { get; set; }

        public string Status { get; set; } = "Upcoming";

        public int ExamSubjectId { get; set; }

        [Required]
        public int SubjectId { get; set; }

        public string? SubjectName { get; set; }

        [DataType(DataType.Date)]
        public DateTime ExamDate { get; set; }

        public TimeSpan StartTime { get; set; }

        public TimeSpan EndTime { get; set; }

        [Range(typeof(decimal), "1", "1000")]
        public decimal MaximumMarks { get; set; }

        [Range(typeof(decimal), "0", "1000")]
        public decimal PassingMarks { get; set; }
    }

    public class ExamFormViewModel
    {
        public int Id { get; set; }

        [Required]
        [StringLength(120)]
        public string ExamName { get; set; } = string.Empty;

        [Required]
        [StringLength(40)]
        public string ExamType { get; set; } = "Mid-Term";

        [Range(1, int.MaxValue, ErrorMessage = "Please select a valid academic year.")]
        public int AcademicYearId { get; set; }

        [Range(1, int.MaxValue, ErrorMessage = "Please select a valid standard.")]
        public int AcademicClassId { get; set; }

        public int? AcademicGroupId { get; set; }

        public int? SectionId { get; set; }

        [DataType(DataType.Date)]
        public DateTime StartDate { get; set; }

        [DataType(DataType.Date)]
        public DateTime EndDate { get; set; }

        public bool IsPublished { get; set; }
    }
}