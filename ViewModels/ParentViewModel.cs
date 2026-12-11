using System.ComponentModel.DataAnnotations;

namespace CampusOne.ViewModels
{
    public class ParentViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Full name is required.")]
        public string FullName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Mobile number is required.")]
        [RegularExpression(@"^[6-9]\d{9}$", ErrorMessage = "Enter a valid 10-digit mobile number.")]
        public string Mobile { get; set; } = string.Empty;

        [EmailAddress]
        public string? Email { get; set; }

        public string? Occupation { get; set; }

        public string? UserId { get; set; }

        [DataType(DataType.Password)]
        [Display(Name = "Temporary Login Password (Optional)")]
        public string? TemporaryPassword { get; set; }

        public int? StudentId { get; set; }
        public string? StudentName { get; set; }
        public string? Relationship { get; set; } = "Parent";
        public bool IsPrimaryGuardian { get; set; } = true;
        public int LinkedStudentsCount { get; set; }
        public List<string> LinkedStudentSummaries { get; set; } = new();
    }
}