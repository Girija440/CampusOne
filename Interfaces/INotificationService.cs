using CampusOne.Models;

namespace CampusOne.Interfaces
{
    public interface INotificationService
    {
        Task<IEnumerable<Notification>> GetUserNotificationsAsync(string userId);

        Task<IEnumerable<Notification>> GetRecentUserNotificationsAsync(string userId, int take = 6);

        Task<int> GetUnreadCountAsync(string userId);

        Task<bool> MarkAsReadAsync(int notificationId, string userId);

        Task<int> MarkAllAsReadAsync(string userId);

        Task<bool> CreateNotificationAsync(Notification notification);

        Task<int> SendBulkNotificationsAsync(
            IEnumerable<string> recipientUserIds,
            string title,
            string message,
            string? notificationType = null,
            string? linkUrl = null,
            string? createdByUserId = null);

        string? NormalizeSafeLocalLink(string? linkUrl);
    }
}
