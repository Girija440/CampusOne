using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace CampusOne.ViewModels
{
    public class AdmissionViewModel
    {
        public int Id { get; set; }

        public string? ApplicationNumber { get; set; }

        [Required]
        [RegularExpression(@"^[A-Za-z]+(?:[ '-][A-Za-z]+)*$")]
        public string FirstName { get; set; } = string.Empty;

        [Required]
        [RegularExpression(@"^[A-Za-z]+(?:[ '-][A-Za-z]+)*$")]
        public string LastName { get; set; } = string.Empty;

        [Required]
        [DataType(DataType.Date)]
        public DateTime? DateOfBirth { get; set; }

        [Required]
        public string Gender { get; set; } = string.Empty;

        public string? Nationality { get; set; }

        public string? BloodGroup { get; set; }

        [Required]
        public int AcademicYearId { get; set; }

        [Required]
        public int AcademicClassId { get; set; }

        public string? PreviousSchool { get; set; }

        [Required]
        public string GuardianName { get; set; } = string.Empty;

        [Required]
        public string GuardianRelationship { get; set; } = string.Empty;

        [Required]
        [RegularExpression(@"^[6-9]\d{9}$")]
        public string GuardianMobile { get; set; } = string.Empty;

        public string? AlternateMobile { get; set; }

        [EmailAddress]
        public string? GuardianEmail { get; set; }

        public string? GuardianOccupation { get; set; }

        [Required]
        public string Street { get; set; } = string.Empty;

        public string? Locality { get; set; }

        [Required]
        public string City { get; set; } = string.Empty;

        public string? District { get; set; }

        [Required]
        public string State { get; set; } = string.Empty;

        [Required]
        [RegularExpression(@"^\d{6}$")]
        public string PinCode { get; set; } = string.Empty;

        public IFormFile? StudentPhoto { get; set; }

        public IFormFile? BirthCertificate { get; set; }

        public IFormFile? TransferCertificate { get; set; }

        public IFormFile? AcademicRecords { get; set; }

        public string? Status { get; set; }

        public string? ReviewRemarks { get; set; }
    }
}