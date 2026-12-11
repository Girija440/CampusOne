using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class Section
    {
        public int Id { get; set; }

        [Required]
        [StringLength(20)]
        public string Name { get; set; } = string.Empty;

        public int AcademicClassId { get; set; }

        public AcademicClass? AcademicClass { get; set; }

        public int? AcademicGroupId { get; set; }

        public AcademicGroup? AcademicGroup { get; set; }

        public int? ClassTeacherId { get; set; }

        public Teacher? ClassTeacher { get; set; }

        public bool IsActive { get; set; } = true;

        public bool IsDemoData { get; set; } = false;

        public ICollection<Student> Students { get; set; }
            = new List<Student>();
    }
}
