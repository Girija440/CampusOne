using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    /// <summary>
    /// Security audit trail for admin-assisted password reset events.
    /// Never stores plain-text reset codes, passwords, or secrets.
    /// </summary>
    public class PasswordResetAuditLog
    {
        public int Id { get; set; }

        [StringLength(450)]
        public string? TargetUserId { get; set; }

        public ApplicationUser? TargetUser { get; set; }

        [StringLength(450)]
        public string? AdminUserId { get; set; }

        public ApplicationUser? AdminUser { get; set; }

        public int? ResetCodeId { get; set; }

        public PasswordResetCode? ResetCode { get; set; }

        [Required]
        [StringLength(60)]
        public string Action { get; set; } = string.Empty;

        [Required]
        [StringLength(40)]
        public string Status { get; set; } = string.Empty;

        [StringLength(250)]
        public string? Notes { get; set; }

        [StringLength(64)]
        public string? IpAddress { get; set; }

        public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;
    }
}

