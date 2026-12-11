using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class TeacherAssignment
    {
        public int Id { get; set; }

        public int TeacherId { get; set; }
        public Teacher? Teacher { get; set; }

        public int AcademicYearId { get; set; }
        public AcademicYear? AcademicYear { get; set; }

        public int AcademicClassId { get; set; }
        public AcademicClass? AcademicClass { get; set; }

        public int? AcademicGroupId { get; set; }
        public AcademicGroup? AcademicGroup { get; set; }

        public int? SectionId { get; set; }
        public Section? Section { get; set; }

        public int SubjectId { get; set; }
        public Subject? Subject { get; set; }
    }
}

