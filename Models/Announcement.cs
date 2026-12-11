
using System.ComponentModel.DataAnnotations;

namespace CampusOne.Models
{
    public class Announcement
    {
        public int Id { get; set; }

        [Required]
        [StringLength(150)]
        public string Title { get; set; } = string.Empty;

        [Required]
        [StringLength(5000)]
        public string Content { get; set; } = string.Empty;

        [Required]
        [StringLength(30)]
        public string TargetRole { get; set; } = "All";

        [StringLength(450)]
        public string? CreatedByUserId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public DateTime? ExpiryDate { get; set; }

        public bool IsPublished { get; set; }
    }
}
