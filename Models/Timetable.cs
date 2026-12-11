
using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class Timetable
    {
        public int Id { get; set; }

        public int? AcademicYearId { get; set; }

        public AcademicYear? AcademicYear { get; set; }

        public int AcademicClassId { get; set; }

        public AcademicClass? AcademicClass { get; set; }

        public int? AcademicGroupId { get; set; }

        public AcademicGroup? AcademicGroup { get; set; }

        public int SectionId { get; set; }

        public Section? Section { get; set; }

        public int SubjectId { get; set; }

        public Subject? Subject { get; set; }

        public int TeacherId { get; set; }

        public Teacher? Teacher { get; set; }

        [Required]
        [StringLength(15)]
        public string DayOfWeek { get; set; } = string.Empty;

        public int? PeriodNumber { get; set; }

        public TimeSpan StartTime { get; set; }

        public TimeSpan EndTime { get; set; }

        [StringLength(30)]
        public string? RoomNumber { get; set; }
    }
}
