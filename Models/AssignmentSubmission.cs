using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class AssignmentSubmission
    {
        public int Id { get; set; }

        public int AssignmentId { get; set; }

        public Assignment? Assignment { get; set; }

        public int StudentId { get; set; }

        public Student? Student { get; set; }

        [StringLength(2000)]
        public string? SubmissionNotes { get; set; }

        [StringLength(500)]
        public string? FileStoredPath { get; set; }

        [StringLength(260)]
        public string? FileOriginalName { get; set; }

        [Required]
        [StringLength(30)]
        public string Status { get; set; } = "Submitted";

        public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;

        public decimal? MarksObtained { get; set; }

        [StringLength(1000)]
        public string? TeacherFeedback { get; set; }

        [StringLength(450)]
        public string? EvaluatedByUserId { get; set; }

        public DateTime? EvaluatedAt { get; set; }
    }
}

