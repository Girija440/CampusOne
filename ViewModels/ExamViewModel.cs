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
}