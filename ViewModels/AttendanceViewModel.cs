using System.ComponentModel.DataAnnotations;

namespace CampusOne.ViewModels
{
    public class AttendanceViewModel
    {
        public int Id { get; set; }

        [Required]
        public int StudentId { get; set; }

        public string? StudentName { get; set; }

        public string? AdmissionNumber { get; set; }

        [Required]
        [DataType(DataType.Date)]
        public DateTime AttendanceDate { get; set; } = DateTime.Today;

        [Required]
        public string Status { get; set; } = "Present";

        public string? Remarks { get; set; }

        public string? MarkedByUserId { get; set; }

        public int AcademicClassId { get; set; }

        public int SectionId { get; set; }

        public List<AttendanceStudentItem> Students { get; set; } = new();
    }

    public class AttendanceStudentItem
    {
        public int StudentId { get; set; }

        public string StudentName { get; set; } = string.Empty;

        public string? AdmissionNumber { get; set; }

        public string Status { get; set; } = "Present";

        public string? Remarks { get; set; }
    }
}