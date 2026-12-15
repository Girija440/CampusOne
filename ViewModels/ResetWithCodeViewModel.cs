using System.ComponentModel.DataAnnotations;

namespace CampusOne.ViewModels
{
    public class ResetWithCodeViewModel
    {
        [Required(ErrorMessage = "Registered email address or Student ID is required.")]
        [StringLength(150, ErrorMessage = "Input cannot exceed 150 characters.")]
        [Display(Name = "Registered Email Address or Student ID")]
        public string Identifier { get; set; } = string.Empty;

        [Required(ErrorMessage = "One-time reset code is required.")]
        [StringLength(32, ErrorMessage = "Reset code cannot exceed 32 characters.")]
        [Display(Name = "One-Time Reset Code")]
        public string ResetCode { get; set; } = string.Empty;

        [Required(ErrorMessage = "New password is required.")]
        [StringLength(100, MinimumLength = 8, ErrorMessage = "Password must be at least 8 characters long.")]
        [DataType(DataType.Password)]
        [Display(Name = "New Password")]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please confirm your new password.")]
        [DataType(DataType.Password)]
        [Compare("Password", ErrorMessage = "Password and confirmation password do not match.")]
        [Display(Name = "Confirm New Password")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}

