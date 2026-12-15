using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    /// <summary>
    /// Tracks the lifecycle of an admin-assisted password reset request:
    /// Pending -> Approved -> CodeGenerated -> Completed (or Rejected).
    /// </summary>
    public class PasswordResetRequest
    {
        public int Id { get; set; }

        [StringLength(450)]
        public string? TargetUserId { get; set; }

        public ApplicationUser? TargetUser { get; set; }

        [Required]
        [StringLength(150)]
        public string SubmittedIdentifier { get; set; } = string.Empty;

        [Required]
        [StringLength(30)]
        public string Status { get; set; } = "Pending";

        [StringLength(450)]
        public string? ReviewedByAdminId { get; set; }

        public ApplicationUser? ReviewedByAdmin { get; set; }

        public DateTime RequestedAtUtc { get; set; } = DateTime.UtcNow;

        public DateTime? ReviewedAtUtc { get; set; }

        [StringLength(300)]
        public string? ReviewNotes { get; set; }

        public DateTime? CompletedAtUtc { get; set; }

        [StringLength(64)]
        public string? RequestIpAddress { get; set; }

        public ICollection<PasswordResetCode> ResetCodes { get; set; } = new List<PasswordResetCode>();
    }
}

