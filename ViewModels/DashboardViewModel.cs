namespace CampusOne.ViewModels
{
    public class DashboardViewModel
    {
        public int TotalStudents { get; set; }

        public int TotalTeachers { get; set; }

        public int TotalParents { get; set; }

        public int TotalClasses { get; set; }

        public int TotalSections { get; set; }

        public int TotalSubjects { get; set; }

        public int TotalStreams { get; set; }

        public int AttendanceTodayPresent { get; set; }

        public int UpcomingExamsCount { get; set; }

        public int TotalAdmissions { get; set; }

        public int PendingAdmissions { get; set; }

        public decimal PendingFees { get; set; }

        public int PendingPasswordResetRequests { get; set; }

        public int UnreadNotificationsCount { get; set; }

        public List<DashboardNotificationItemViewModel> AdminNotifications { get; set; } = new();

        public List<DashboardActivityViewModel> RecentActivities
        {
            get;
            set;
        } = new();

        public List<DashboardAnnouncementViewModel> RecentAnnouncements
        {
            get;
            set;
        } = new();
    }

    public class DashboardNotificationItemViewModel
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string NotificationType { get; set; } = "General";
        public string OpenUrl { get; set; } = "/Notification";
        public bool IsRead { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class DashboardActivityViewModel
    {
        public string Title { get; set; } = string.Empty;

        public string Description { get; set; } = string.Empty;

        public DateTime Date { get; set; }

        public string? ActivityType { get; set; }
    }

    public class DashboardAnnouncementViewModel
    {
        public string Title { get; set; } = string.Empty;

        public string? Description { get; set; }

        public DateTime Date { get; set; }
    }
}