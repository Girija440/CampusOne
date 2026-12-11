using System.ComponentModel.DataAnnotations;

namespace CampusOne.ViewModels
{
    public class UserManagementItemViewModel
    {
        public string Id { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Mobile { get; set; }
        public string Role { get; set; } = "Parent";
        public bool IsActive { get; set; }
        public bool MustChangePassword { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class UserManagementPageViewModel
    {
        public List<UserManagementItemViewModel> Users { get; set; } = new();
        public List<string> AvailableRoles { get; set; } = new() { "Admin", "Teacher", "Parent", "Student" };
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

