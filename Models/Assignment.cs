using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class Assignment
    {
        public int Id { get; set; }

        public int AcademicYearId { get; set; }

        public AcademicYear? AcademicYear { get; set; }

        public int AcademicClassId { get; set; }

        public AcademicClass? AcademicClass { get; set; }

        public int? SectionId { get; set; }

        public Section? Section { get; set; }

        public int? AcademicGroupId { get; set; }

        public AcademicGroup? AcademicGroup { get; set; }

        public int SubjectId { get; set; }

        public Subject? Subject { get; set; }

        public int TeacherId { get; set; }

        public Teacher? Teacher { get; set; }

        [Required]
        [StringLength(150)]
        public string Title { get; set; } = string.Empty;

        [Required]
        [StringLength(4000)]
        public string Instructions { get; set; } = string.Empty;

        public DateTime AssignedDate { get; set; } = DateTime.Today;

        public DateTime DueDate { get; set; }

        public decimal MaxMarks { get; set; } = 100m;

        [StringLength(500)]
        public string? AttachmentStoredPath { get; set; }

        [StringLength(260)]
        public string? AttachmentFileName { get; set; }

        public bool AllowSubmissions { get; set; } = true;

        public bool IsActive { get; set; } = true;

        [StringLength(450)]
        public string? CreatedByUserId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public ICollection<AssignmentSubmission> Submissions { get; set; }
            = new List<AssignmentSubmission>();
    }
}

