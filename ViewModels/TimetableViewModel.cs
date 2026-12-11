using System.ComponentModel.DataAnnotations;

namespace CampusOne.ViewModels
{
    public class TimetableViewModel
    {
        public int Id { get; set; }

        [Display(Name = "Academic Year")]
        public int? AcademicYearId { get; set; }

        public string? AcademicYearName { get; set; }

        [Required(ErrorMessage = "Please select a standard.")]
        public int AcademicClassId { get; set; }

        public string? ClassName { get; set; }

        public int? AcademicGroupId { get; set; }
        public string? GroupName { get; set; }

        [Required(ErrorMessage = "Please select a section.")]
        public int SectionId { get; set; }

        public string? SectionName { get; set; }

        [Range(1, 12, ErrorMessage = "Period number must be between 1 and 12.")]
        public int PeriodNumber { get; set; } = 1;

        [Required(ErrorMessage = "Please select a subject.")]
        public int SubjectId { get; set; }

        public string? SubjectName { get; set; }

        [Required(ErrorMessage = "Please select a teacher.")]
        public int TeacherId { get; set; }

        public string? TeacherName { get; set; }

        [Required(ErrorMessage = "Please select a day of the week.")]
        public string DayOfWeek { get; set; } = string.Empty;

        [Required(ErrorMessage = "Start time is required.")]
        public TimeSpan StartTime { get; set; }

        [Required(ErrorMessage = "End time is required.")]
        public TimeSpan EndTime { get; set; }

        [StringLength(30, ErrorMessage = "Room number cannot exceed 30 characters.")]
        public string? RoomNumber { get; set; }
    }
}