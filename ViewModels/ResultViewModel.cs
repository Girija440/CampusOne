using System.ComponentModel.DataAnnotations;

namespace CampusOne.ViewModels
{
    public class ResultViewModel
    {
        public int Id { get; set; }

        [Required]
        public int StudentId { get; set; }

        public string? StudentName { get; set; }

        public string? AdmissionNumber { get; set; }

        [Required]
        public int ExamId { get; set; }

        public string? ExamName { get; set; }

        [Required]
        public int ExamSubjectId { get; set; }

        public string? SubjectName { get; set; }

        [Range(typeof(decimal), "0", "1000")]
        public decimal MaximumMarks { get; set; }

        [Range(typeof(decimal), "0", "1000")]
        public decimal PassingMarks { get; set; }

        [Range(typeof(decimal), "0", "1000")]
        public decimal ObtainedMarks { get; set; }

        public string? Grade { get; set; }

        public string? Remarks { get; set; }

        public decimal Percentage { get; set; }
    }
}