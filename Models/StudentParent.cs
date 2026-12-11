
using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class StudentParent
    {
        public int StudentId { get; set; }

        public Student? Student { get; set; }

        public int ParentId { get; set; }

        public Parent? Parent { get; set; }

        [Required]
        [StringLength(30)]
        public string Relationship { get; set; } = string.Empty;

        public bool IsPrimaryGuardian { get; set; }
    }
}
