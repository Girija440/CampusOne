using CampusOne.Models;

namespace CampusOne.Interfaces
{
    public interface IAdminPasswordResetService
    {
        Task<ApplicationUser?> FindUserByEmailOrStudentIdAsync(
            string identifier,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyList<AdminResetUserSummary>> SearchUsersAsync(
            string? search,
            CancellationToken cancellationToken = default);

        Task<AdminResetUserSummary?> GetUserSummaryAsync(
            string userId,
            CancellationToken cancellationToken = default);

        Task<IReadOnlyList<AdminResetRequestSummary>> GetResetRequestsAsync(
            string? statusFilter = null,
            string? search = null,
            CancellationToken cancellationToken = default);

        Task<AdminResetRequestDetail?> GetResetRequestDetailsAsync(
            int requestId,
            CancellationToken cancellationToken = default);

        Task<int> GetPendingRequestCountAsync(
            CancellationToken cancellationToken = default);

        Task<IReadOnlyList<AdminResetAuditEntry>> GetRecentAuditLogsAsync(
            int count = 25,
            CancellationToken cancellationToken = default);

        Task<bool> SubmitResetRequestAsync(
            string identifier,
            string? ipAddress,
            CancellationToken cancellationToken = default);

        Task<AdminResetActionResult> ApproveResetRequestAsync(
            int requestId,
            string adminUserId,
            string? reviewNotes,
            string? ipAddress,
            CancellationToken cancellationToken = default);

        Task<AdminResetActionResult> RejectResetRequestAsync(
            int requestId,
            string adminUserId,
            string? reviewNotes,
            string? ipAddress,
            CancellationToken cancellationToken = default);

        Task<AdminResetCodeGenerationResult> GenerateCodeForRequestAsync(
            int requestId,
            string adminUserId,
            string? ipAddress,
            CancellationToken cancellationToken = default);

        Task<AdminResetCodeGenerationResult> GenerateResetCodeAsync(
            string targetUserId,
            string adminUserId,
            string? ipAddress,
            CancellationToken cancellationToken = default);

        Task<AdminResetVerificationResult> ResetPasswordWithCodeAsync(
            string identifier,
            string resetCode,
            string newPassword,
            string? ipAddress,
            CancellationToken cancellationToken = default);

        Task<AdminResetActionResult> SetTemporaryPasswordAsync(
            string targetUserId,
            string adminUserId,
            string temporaryPassword,
            string? ipAddress,
            CancellationToken cancellationToken = default);

        Task RecordAdminSecurityEventAsync(
            string targetUserId,
            string adminUserId,
            string action,
            string status,
            string notes,
            string? ipAddress,
            CancellationToken cancellationToken = default);
    }

    public sealed class AdminResetUserSummary
    {
        public string UserId { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Mobile { get; set; }
        public string Role { get; set; } = "Parent";
        public string? StudentId { get; set; }
        public string? EmployeeNumber { get; set; }
        public bool IsActive { get; set; }
        public bool MustChangePassword { get; set; }
        public DateTime CreatedAt { get; set; }
        public int ActiveResetCodeCount { get; set; }
    }

    public sealed class AdminResetRequestSummary
    {
        public int Id { get; set; }
        public string? TargetUserId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string? StudentId { get; set; }
        public string SubmittedIdentifier { get; set; } = string.Empty;
        public string Status { get; set; } = "Pending";
        public string? ReviewedByEmail { get; set; }
        public DateTime RequestedAtUtc { get; set; }
        public DateTime? ReviewedAtUtc { get; set; }
        public DateTime? CompletedAtUtc { get; set; }
        public string? ReviewNotes { get; set; }
        public bool HasActiveCode { get; set; }
        public DateTime? ActiveCodeExpiresAtUtc { get; set; }
    }

    public sealed class AdminResetRequestDetail
    {
        public int Id { get; set; }
        public string Status { get; set; } = "Pending";
        public string SubmittedIdentifier { get; set; } = string.Empty;
        public DateTime RequestedAtUtc { get; set; }
        public string? ReviewedByAdminId { get; set; }
        public string? ReviewedByEmail { get; set; }
        public DateTime? ReviewedAtUtc { get; set; }
        public string? ReviewNotes { get; set; }
        public DateTime? CompletedAtUtc { get; set; }
        public AdminResetUserSummary? TargetUser { get; set; }
        public DateTime? LatestCodeCreatedAtUtc { get; set; }
        public DateTime? LatestCodeExpiresAtUtc { get; set; }
        public int LatestCodeFailedAttempts { get; set; }
        public bool LatestCodeIsActive { get; set; }
        public List<AdminResetAuditEntry> RelatedAuditLogs { get; set; } = new();
    }

    public sealed class AdminResetActionResult
    {
        public bool Succeeded { get; set; }
        public string? Message { get; set; }
    }

    public sealed class AdminResetAuditEntry
    {
        public int Id { get; set; }
        public string? TargetUserId { get; set; }
        public string? TargetEmail { get; set; }
        public string? AdminUserId { get; set; }
        public string? AdminEmail { get; set; }
        public string Action { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string? Notes { get; set; }
        public DateTime OccurredAtUtc { get; set; }
    }

    public sealed class AdminResetCodeGenerationResult
    {
        public bool Succeeded { get; set; }
        public int? RequestId { get; set; }
        public string? PlainTextCode { get; set; }
        public DateTime? ExpiresAtUtc { get; set; }
        public int RevokedPreviousCount { get; set; }
        public string? ErrorMessage { get; set; }
    }

    public sealed class AdminResetVerificationResult
    {
        public bool Succeeded { get; set; }
        public bool IsRateLimited { get; set; }
        public List<string> Errors { get; set; } = new();
    }
}
