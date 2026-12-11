using System.ComponentModel.DataAnnotations;

namespace CampusOne.ViewModels
{
    public class LinkGoogleAccountViewModel
    {
        public string Email { get; set; } = string.Empty;

        public string ProviderDisplayName { get; set; } = "Google";

        public string? ReturnUrl { get; set; }

        [Required(ErrorMessage = "Please enter your existing CampusOne password to confirm account linking.")]
        [DataType(DataType.Password)]
        [Display(Name = "Existing CampusOne Password")]
        public string Password { get; set; } = string.Empty;
    }
}

