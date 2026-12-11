using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class Subject
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [StringLength(20)]
        public string? SubjectCode { get; set; }

        public int AcademicClassId { get; set; }

        public AcademicClass? AcademicClass { get; set; }

        public bool IsActive { get; set; } = true;

        public bool IsDemoData { get; set; } = false;

        public ICollection<AcademicGroupSubject> AcademicGroupSubjects { get; set; }
            = new List<AcademicGroupSubject>();
    }
}
