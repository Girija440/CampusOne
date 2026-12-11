using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class AcademicEvent
    {
        public int Id { get; set; }

        [Required]
        [StringLength(150)]
        public string Title { get; set; } = string.Empty;

        [StringLength(2000)]
        public string? Description { get; set; }

        [Required]
        [StringLength(40)]
        public string Category { get; set; } = "Event";

        public DateTime StartDate { get; set; }

        public DateTime EndDate { get; set; }

        public bool IsAllDay { get; set; } = true;

        [StringLength(100)]
        public string? Location { get; set; }

        [Required]
        [StringLength(30)]
        public string TargetRole { get; set; } = "All";

        public int? AcademicYearId { get; set; }

        public AcademicYear? AcademicYear { get; set; }

        public int? AcademicClassId { get; set; }

        public AcademicClass? AcademicClass { get; set; }

        public bool IsActive { get; set; } = true;

        [StringLength(450)]
        public string? CreatedByUserId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}

