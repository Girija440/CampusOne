using System.ComponentModel.DataAnnotations;

namespace CampusOne.ViewModels
{
    public class AcademicClassViewModel
    {
        public int AcademicYearId { get; set; }

        [Required]
        public string AcademicYearName { get; set; } = string.Empty;

        public DateTime StartDate { get; set; }

        public DateTime EndDate { get; set; }

        public bool IsCurrent { get; set; }

        public int ClassId { get; set; }

        [Required]
        public string ClassName { get; set; } = string.Empty;

        public int SectionId { get; set; }

        [Required]
        public string SectionName { get; set; } = string.Empty;

        public int SubjectId { get; set; }

        [Required]
        public string SubjectName { get; set; } = string.Empty;

        public string? SubjectCode { get; set; }
    }
}