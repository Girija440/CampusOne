using System.ComponentModel.DataAnnotations;

namespace CampusOne.ViewModels
{
    public class ForgotPasswordViewModel
    {
        [Required(ErrorMessage = "Registered email address or Student ID is required.")]
        [StringLength(150, ErrorMessage = "Input cannot exceed 150 characters.")]
        [Display(Name = "Registered Email Address or Student ID")]
        public string Identifier { get; set; } = string.Empty;
    }
}
