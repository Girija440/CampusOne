
using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class Parent
    {
        public int Id { get; set; }

        [Required]
        [StringLength(100)]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [Phone]
        [StringLength(20)]
        public string Mobile { get; set; } = string.Empty;

        [EmailAddress]
        [StringLength(150)]
        public string? Email { get; set; }

        [StringLength(100)]
        public string? Occupation { get; set; }

        [StringLength(450)]
        public string? UserId { get; set; }

        public bool IsActive { get; set; } = true;

        public bool IsDemoData { get; set; } = false;

        public ICollection<StudentParent> StudentParents { get; set; }
            = new List<StudentParent>();
    }
}
