
using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class Student
    {
        public int Id { get; set; }

        public int? AdmissionId { get; set; }

        public Admission? Admission { get; set; }

        [Required]
        [StringLength(30)]
        public string AdmissionNumber { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string LastName { get; set; } = string.Empty;

        public DateTime DateOfBirth { get; set; }

        [StringLength(20)]
        public string Gender { get; set; } = string.Empty;

        [EmailAddress]
        [StringLength(150)]
        public string? Email { get; set; }

        [StringLength(450)]
        public string? UserId { get; set; }

        public int AcademicClassId { get; set; }

        public AcademicClass? AcademicClass { get; set; }

        public int? SectionId { get; set; }

        public Section? Section { get; set; }

        public int? AcademicGroupId { get; set; }

        public AcademicGroup? AcademicGroup { get; set; }

        public DateTime EnrollmentDate { get; set; } = DateTime.UtcNow;

        public bool IsActive { get; set; } = true;

        public bool IsDemoData { get; set; } = false;

        public ICollection<StudentParent> StudentParents { get; set; }
            = new List<StudentParent>();

        public ICollection<Attendance> Attendances { get; set; }
            = new List<Attendance>();
    }
}
