using System.ComponentModel.DataAnnotations;

namespace CampusOne.ViewModels
{
    public class AcademicEventFormViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Event title is required.")]
        [StringLength(150, ErrorMessage = "Title cannot exceed 150 characters.")]
        public string Title { get; set; } = string.Empty;

        [StringLength(2000, ErrorMessage = "Description cannot exceed 2000 characters.")]
        public string? Description { get; set; }

        [Required(ErrorMessage = "Please select a category.")]
        [StringLength(40)]
        public string Category { get; set; } = "School Events";

        [Required]
        [DataType(DataType.Date)]
        public DateTime StartDate { get; set; } = DateTime.Today;

        [Required]
        [DataType(DataType.Date)]
        public DateTime EndDate { get; set; } = DateTime.Today;

        public bool IsAllDay { get; set; } = true;

        [StringLength(100)]
        public string? Location { get; set; }

        [Required]
        [StringLength(30)]
        public string TargetRole { get; set; } = "All";

        public int? AcademicYearId { get; set; }

        public int? AcademicClassId { get; set; }

        public bool IsActive { get; set; } = true;
    }

    public class CalendarDisplayItemViewModel
    {
        public int? EventId { get; set; }
        public string SourceType { get; set; } = "AcademicEvent"; // AcademicEvent | Exam | Assignment
        public string? SourceUrl { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string Category { get; set; } = "School Events";
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public bool IsAllDay { get; set; }
        public string? Location { get; set; }
        public string TargetRole { get; set; } = "All";
        public string? ClassName { get; set; }
        public bool IsActive { get; set; } = true;
    }

    public class AcademicCalendarViewModel
    {
        public int Year { get; set; }
        public int Month { get; set; }
        public string MonthName => new DateTime(Year, Month, 1).ToString("MMMM yyyy");
        public string? SelectedCategory { get; set; }
        public int? SelectedClassId { get; set; }

        public List<CalendarDisplayItemViewModel> MonthItems { get; set; } = new();
        public List<CalendarDisplayItemViewModel> UpcomingItems { get; set; } = new();
    }
}

