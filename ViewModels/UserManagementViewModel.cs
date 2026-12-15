using System.ComponentModel.DataAnnotations;
using CampusOne.Interfaces;

namespace CampusOne.ViewModels
{
    public class UserManagementItemViewModel
    {
        public string Id { get; set; } = string.Empty;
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

    public class UserManagementPageViewModel
    {
        public string? SearchTerm { get; set; }
        public string RequestStatusFilter { get; set; } = "All";
        public int PendingResetRequestCount { get; set; }
        public List<AdminResetRequestSummary> ResetRequests { get; set; } = new();
        public List<UserManagementItemViewModel> Users { get; set; } = new();
        public List<string> AvailableRoles { get; set; } = new() { "Admin", "Teacher", "Parent", "Student" };
        public List<AdminResetAuditEntry> RecentAuditLogs { get; set; } = new();
    }

    public class ReviewResetRequestViewModel
    {
        public AdminResetRequestDetail Request { get; set; } = new();
        public bool ConfirmIdentityVerified { get; set; }
        public string? ReviewNotes { get; set; }
    }

    public class ConfirmResetCodeViewModel
    {
        public AdminResetUserSummary TargetUser { get; set; } = new();

        [Required]
        public string UserId { get; set; } = string.Empty;

        [Display(Name = "I have independently verified this user's identity.")]
        public bool ConfirmIdentityVerified { get; set; }
    }

    public class ResetCodeIssuedViewModel
    {
        public string TargetFullName { get; set; } = string.Empty;
        public string TargetEmail { get; set; } = string.Empty;
        public string TargetRole { get; set; } = string.Empty;
        public string? TargetStudentId { get; set; }
        public string PlainTextCode { get; set; } = string.Empty;
        public DateTime ExpiresAtUtc { get; set; }
        public int RevokedPreviousCount { get; set; }
    }

    public class ProfileViewModel
    {
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }
        public string Role { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public string? IdentifierLabel { get; set; }
        public string? IdentifierValue { get; set; }
        public string? SecondaryLabel { get; set; }
        public string? SecondaryValue { get; set; }
        public List<string> LinkedRecords { get; set; } = new();
        public bool IsGoogleLinked { get; set; }
        public bool IsGoogleConfigured { get; set; }
        public bool HasLocalPassword { get; set; }
    }
}
