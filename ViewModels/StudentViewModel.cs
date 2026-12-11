using System.ComponentModel.DataAnnotations;

namespace CampusOne.ViewModels
{
    public class StudentViewModel
    {
        public int Id { get; set; }

        public string? AdmissionNumber { get; set; }

        [Required(ErrorMessage = "First name is required.")]
        public string FirstName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Last name is required.")]
        public string LastName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Date of birth is required.")]
        [DataType(DataType.Date)]
        public DateTime DateOfBirth { get; set; } = new DateTime(2012, 1, 1);

        [Required(ErrorMessage = "Gender is required.")]
        public string Gender { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please select a class.")]
        public int AcademicClassId { get; set; }

        public int? AcademicGroupId { get; set; }

        [Required(ErrorMessage = "Please select a section.")]
        public int SectionId { get; set; }

        public string? ClassName { get; set; }
        public string? GroupName { get; set; }
        public string? SectionName { get; set; }
        public string? ClassTeacherName { get; set; }
        public List<string> ApplicableSubjects { get; set; } = new();

        [DataType(DataType.Date)]
        public DateTime EnrollmentDate { get; set; } = DateTime.Today;

        public bool IsActive { get; set; } = true;

        public string? UserId { get; set; }

        [EmailAddress(ErrorMessage = "Enter a valid student email address.")]
        [Display(Name = "Student Login Email (Optional)")]
        public string? Email { get; set; }

        [DataType(DataType.Password)]
        [Display(Name = "Temporary Student Password")]
        public string? TemporaryPassword { get; set; }

        public int? ExistingParentId { get; set; }

        public string? ParentName { get; set; }

        [RegularExpression(@"^$|^[6-9]\d{9}$", ErrorMessage = "Enter a valid 10-digit mobile number.")]
        public string? ParentMobile { get; set; }

        [EmailAddress]
        public string? ParentEmail { get; set; }

        public string? ParentRelationship { get; set; } = "Parent";

        public string? ProfileImagePath { get; set; }
    }
}