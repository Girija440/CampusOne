using System.ComponentModel.DataAnnotations;

namespace CampusOne.ViewModels
{
    public class AnnouncementViewModel
    {
        public int Id { get; set; }

        [Required]
        [StringLength(150)]
        public string Title { get; set; } = string.Empty;

        [Required]
        [StringLength(5000)]
        public string Content { get; set; } = string.Empty;

        [Required]
        public string TargetRole { get; set; } = "All";

        public DateTime CreatedAt { get; set; }

        public DateTime? ExpiryDate { get; set; }

        public bool IsPublished { get; set; }

        public string? CreatedByUserId { get; set; }
    }
}