
using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class Teacher
    {
        public int Id { get; set; }

        [Required]
        [StringLength(30)]
        public string EmployeeNumber { get; set; } = string.Empty;

        [Required]
        [StringLength(100)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [StringLength(150)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [Phone]
        [StringLength(20)]
        public string Mobile { get; set; } = string.Empty;

        [StringLength(100)]
        public string? Designation { get; set; }

        [StringLength(450)]
        public string? UserId { get; set; }

        public DateTime JoiningDate { get; set; }

        public bool IsActive { get; set; } = true;

        public bool IsDemoData { get; set; } = false;

        public ICollection<Section> ClassTeacherSections { get; set; }
            = new List<Section>();
    }
}
