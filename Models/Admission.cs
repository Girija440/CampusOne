
using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class Admission
    {
        public int Id { get; set; }

        [Required]
        [StringLength(30)]
        public string ApplicationNumber { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string FirstName { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string LastName { get; set; } = string.Empty;

        public DateTime DateOfBirth { get; set; }

        [Required]
        [StringLength(20)]
        public string Gender { get; set; } = string.Empty;

        [StringLength(50)]
        public string? Nationality { get; set; }

        [StringLength(20)]
        public string? BloodGroup { get; set; }

        public int AcademicYearId { get; set; }

        public AcademicYear? AcademicYear { get; set; }

        public int AcademicClassId { get; set; }

        public AcademicClass? AcademicClass { get; set; }

        [StringLength(150)]
        public string? PreviousSchool { get; set; }

        [Required]
        [StringLength(100)]
        public string GuardianName { get; set; } = string.Empty;

        [Required]
        [StringLength(30)]
        public string GuardianRelationship { get; set; } = string.Empty;

        [Required]
        [Phone]
        [StringLength(20)]
        public string GuardianMobile { get; set; } = string.Empty;

        [Phone]
        [StringLength(20)]
        public string? AlternateMobile { get; set; }

        [EmailAddress]
        [StringLength(150)]
        public string? GuardianEmail { get; set; }

        [StringLength(100)]
        public string? GuardianOccupation { get; set; }

        [Required]
        [StringLength(200)]
        public string Street { get; set; } = string.Empty;

        [StringLength(100)]
        public string? Locality { get; set; }

        [Required]
        [StringLength(100)]
        public string City { get; set; } = string.Empty;

        [StringLength(100)]
        public string? District { get; set; }

        [Required]
        [StringLength(100)]
        public string State { get; set; } = string.Empty;

        [Required]
        [RegularExpression(@"^\d{6}$")]
        public string PinCode { get; set; } = string.Empty;

        [Required]
        [StringLength(30)]
        public string Status { get; set; } = "Submitted";

        public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;

        public DateTime? ReviewedAt { get; set; }

        public string? ReviewedByUserId { get; set; }

        [StringLength(1000)]
        public string? ReviewRemarks { get; set; }

        [StringLength(450)]
        public string? SubmittedByUserId { get; set; }

        [StringLength(64)]
        public string? TrackingToken { get; set; }

        public ICollection<AdmissionDocument> Documents { get; set; }
            = new List<AdmissionDocument>();
    }
}
