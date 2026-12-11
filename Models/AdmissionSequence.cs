
using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class AdmissionSequence
    {
        [Key]
        [StringLength(10)]
        public string YearKey { get; set; } = string.Empty;

        public int LastNumber { get; set; }
    }
}
