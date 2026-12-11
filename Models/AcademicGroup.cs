using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class AcademicGroup
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [StringLength(20)]
        public string? Code { get; set; }

        public int AcademicYearId { get; set; }
        public AcademicYear? AcademicYear { get; set; }

        public int AcademicClassId { get; set; }
        public AcademicClass? AcademicClass { get; set; }

        public bool IsActive { get; set; } = true;
        public bool IsDemoData { get; set; } = false;

        public ICollection<AcademicGroupSubject> GroupSubjects { get; set; }
            = new List<AcademicGroupSubject>();

        public ICollection<Section> Sections { get; set; }
            = new List<Section>();

        public ICollection<Student> Students { get; set; }
            = new List<Student>();
    }
}

