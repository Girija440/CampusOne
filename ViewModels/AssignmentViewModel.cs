using System.ComponentModel.DataAnnotations;
using CampusOne.Models;
using Microsoft.AspNetCore.Http;

namespace CampusOne.ViewModels
{
    public class AssignmentIndexViewModel
    {
        public int PendingCount { get; set; }
        public int SubmittedCount { get; set; }
        public int OverdueCount { get; set; }
        public int EvaluatedCount { get; set; }

        public int? SelectedAcademicYearId { get; set; }
        public int? SelectedClassId { get; set; }
        public int? SelectedSectionId { get; set; }
        public int? SelectedSubjectId { get; set; }
        public int? SelectedStudentId { get; set; }
        public string? SelectedStatus { get; set; }

        public List<AssignmentListItemViewModel> Items { get; set; } = new();
    }

    public class AssignmentListItemViewModel
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string AcademicYearName { get; set; } = "-";
        public string ClassName { get; set; } = "-";
        public string? GroupName { get; set; }
        public string SectionName { get; set; } = "All Sections";
        public string SubjectName { get; set; } = "-";
        public string TeacherName { get; set; } = "-";
        public DateTime AssignedDate { get; set; }
        public DateTime DueDate { get; set; }
        public decimal MaxMarks { get; set; }
        public bool HasAttachment { get; set; }
        public bool AllowSubmissions { get; set; }
        public bool IsActive { get; set; }
        public bool IsOverdue { get; set; }

        // Aggregated counts for Admin / Teacher
        public int TotalEligibleStudents { get; set; }
        public int SubmittedCount { get; set; }
        public int EvaluatedCount { get; set; }

        // Status for Student / Parent scoped view
        public string DisplayStatus { get; set; } = "Pending";
        public string? StudentName { get; set; }
        public decimal? MarksObtained { get; set; }
        public string? TeacherFeedback { get; set; }
    }

    public class AssignmentFormViewModel
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Please select an academic year.")]
        public int AcademicYearId { get; set; }

        [Required(ErrorMessage = "Please select a standard.")]
        public int AcademicClassId { get; set; }

        public int? AcademicGroupId { get; set; }

        public int? SectionId { get; set; }

        [Required(ErrorMessage = "Please select a subject.")]
        public int SubjectId { get; set; }

        [Required(ErrorMessage = "Please select a teacher.")]
        public int TeacherId { get; set; }

        [Required(ErrorMessage = "Assignment title is required.")]
        [StringLength(150, ErrorMessage = "Title cannot exceed 150 characters.")]
        public string Title { get; set; } = string.Empty;

        [Required(ErrorMessage = "Detailed instructions are required.")]
        [StringLength(4000, ErrorMessage = "Instructions cannot exceed 4000 characters.")]
        public string Instructions { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Date)]
        public DateTime AssignedDate { get; set; } = DateTime.Today;

        [Required]
        [DataType(DataType.Date)]
        public DateTime DueDate { get; set; } = DateTime.Today.AddDays(7);

        [Range(typeof(decimal), "1", "1000", ErrorMessage = "Max marks must be between 1 and 1000.")]
        public decimal MaxMarks { get; set; } = 100m;

        public bool AllowSubmissions { get; set; } = true;

        public bool IsActive { get; set; } = true;

        public IFormFile? Attachment { get; set; }

        public string? ExistingAttachmentName { get; set; }
    }

    public class AssignmentSubmissionInputViewModel
    {
        [Required]
        public int AssignmentId { get; set; }

        [StringLength(2000, ErrorMessage = "Notes cannot exceed 2000 characters.")]
        public string? SubmissionNotes { get; set; }

        public IFormFile? SubmissionFile { get; set; }
    }

    public class AssignmentDetailsViewModel
    {
        public Assignment Assignment { get; set; } = null!;
        public bool IsOverdue { get; set; }
        public int TotalEligibleStudents { get; set; }
        public bool CanSubmit { get; set; }
        public bool CanManage { get; set; }
        public AssignmentSubmission? MySubmission { get; set; }
        public List<(Student Student, AssignmentSubmission? Submission)> ChildSubmissions { get; set; } = new();
        public List<AssignmentSubmission> AllSubmissions { get; set; } = new();
        public AssignmentSubmissionInputViewModel SubmissionInput { get; set; } = new();
    }
}

