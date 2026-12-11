using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class AcademicClass
    {
        public int Id { get; set; }

        [Required]
        [StringLength(50)]
        public string Name { get; set; } = string.Empty;

        public int DisplayOrder { get; set; } = 99;

        public bool IsHigherSecondary { get; set; } = false;

        public bool IsActive { get; set; } = true;

        public bool IsDemoData { get; set; } = false;

        public int AcademicYearId { get; set; }

        public AcademicYear? AcademicYear { get; set; }

        public ICollection<Section> Sections { get; set; }
            = new List<Section>();

        public ICollection<Subject> Subjects { get; set; }
            = new List<Subject>();

        public ICollection<AcademicGroup> AcademicGroups { get; set; }
            = new List<AcademicGroup>();

        public ICollection<Student> Students { get; set; }
            = new List<Student>();
    }
}
