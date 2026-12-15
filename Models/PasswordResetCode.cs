using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    /// <summary>
    /// Stores a salted cryptographic hash of a single-use, admin-issued password reset code.
    /// Plain-text reset codes are never persisted.
    /// </summary>
    public class PasswordResetCode
    {
        public int Id { get; set; }

        [Required]
        [StringLength(450)]
        public string TargetUserId { get; set; } = string.Empty;

        public ApplicationUser? TargetUser { get; set; }

        [Required]
        [StringLength(450)]
        public string IssuedByAdminId { get; set; } = string.Empty;

        public ApplicationUser? IssuedByAdmin { get; set; }

        [Required]
        [StringLength(64)]
        public string CodeSalt { get; set; } = string.Empty;

        [Required]
        [StringLength(128)]
        public string CodeHash { get; set; } = string.Empty;

        public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

        public DateTime ExpiresAtUtc { get; set; }

        public int FailedAttempts { get; set; }

        public bool IsUsed { get; set; }

        public DateTime? UsedAtUtc { get; set; }

        public bool IsRevoked { get; set; }

        public DateTime? RevokedAtUtc { get; set; }

        public int? RequestId { get; set; }

        public PasswordResetRequest? Request { get; set; }
    }
}

