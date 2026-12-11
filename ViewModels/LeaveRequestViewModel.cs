using System.ComponentModel.DataAnnotations;

namespace CampusOne.ViewModels
{
    public class LeaveRequestViewModel
    {
        public int Id { get; set; }

        public string? UserId { get; set; }

        public string ApplicantRole { get; set; } = string.Empty;

        [Required]
        [StringLength(150)]
        public string Reason { get; set; } = string.Empty;

        [StringLength(2000)]
        public string? Description { get; set; }

        [Required]
        [DataType(DataType.Date)]
        public DateTime StartDate { get; set; }

        [Required]
        [DataType(DataType.Date)]
        public DateTime EndDate { get; set; }

        public string Status { get; set; } = "Pending";

        public string? ReviewedByUserId { get; set; }

        public DateTime? ReviewedAt { get; set; }

        public string? ReviewRemarks { get; set; }

        public DateTime CreatedAt { get; set; }
    }
}