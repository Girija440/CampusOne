
using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class ExamSubject
    {
        public int Id { get; set; }

        public int ExamId { get; set; }

        public Exam? Exam { get; set; }

        public int SubjectId { get; set; }

        public Subject? Subject { get; set; }

        public DateTime ExamDate { get; set; }

        public TimeSpan StartTime { get; set; }

        public TimeSpan EndTime { get; set; }

        public decimal MaximumMarks { get; set; }

        public decimal PassingMarks { get; set; }
    }
}
