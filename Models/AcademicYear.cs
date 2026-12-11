
using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class AcademicYear
    {
        public int Id { get; set; }

        [Required]
        [StringLength(20)]
        public string Name { get; set; } = string.Empty;

        public DateTime StartDate { get; set; }

        public DateTime EndDate { get; set; }

        public bool IsCurrent { get; set; }

        public ICollection<AcademicClass> AcademicClasses { get; set; }
            = new List<AcademicClass>();
    }
}
