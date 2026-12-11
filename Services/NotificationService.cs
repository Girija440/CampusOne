using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Services
{
    public class NotificationService : INotificationService
    {
        private readonly ApplicationDbContext _context;

        public NotificationService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Notification>> GetUserNotificationsAsync(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId)) return Array.Empty<Notification>();

            return await _context.Notifications
                .Where(n => n.UserId == userId)
                .OrderByDescending(n => n.CreatedAt)
                .ToListAsync();
        }

        public async Task<IEnumerable<Notification>> GetRecentUserNotificationsAsync(string userId, int take = 6)
        {
            if (string.IsNullOrWhiteSpace(userId)) return Array.Empty<Notification>();

            return await _context.Notifications
                .Where(n => n.UserId == userId)
                .OrderByDescending(n => n.CreatedAt)
                .Take(Math.Clamp(take, 1, 20))
                .ToListAsync();
        }

        public async Task<int> GetUnreadCountAsync(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId)) return 0;

            return await _context.Notifications
                .CountAsync(n => n.UserId == userId && !n.IsRead);
        }

        public async Task<bool> MarkAsReadAsync(int notificationId, string userId)
        {
            var notification = await _context.Notifications
                .FirstOrDefaultAsync(n => n.Id == notificationId && n.UserId == userId);

            if (notification == null)
                return false;

            if (!notification.IsRead)
            {
                notification.IsRead = true;
                notification.ReadAt = DateTime.UtcNow;
                return await _context.SaveChangesAsync() > 0;
            }

            return true;
        }

        public async Task<int> MarkAllAsReadAsync(string userId)
        {
            if (string.IsNullOrWhiteSpace(userId)) return 0;

            var unread = await _context.Notifications
                .Where(n => n.UserId == userId && !n.IsRead)
                .ToListAsync();

            if (!unread.Any()) return 0;

            var now = DateTime.UtcNow;
            foreach (var n in unread)
            {
                n.IsRead = true;
                n.ReadAt = now;
            }

            await _context.SaveChangesAsync();
            return unread.Count;
        }

        public async Task<bool> CreateNotificationAsync(Notification notification)
        {
            if (string.IsNullOrWhiteSpace(notification.UserId) ||
                string.IsNullOrWhiteSpace(notification.Title) ||
                string.IsNullOrWhiteSpace(notification.Message))
            {
                return false;
            }

            var safeTitle = notification.Title.Trim();
            var safeMessage = notification.Message.Trim();
            var recentCutoff = DateTime.UtcNow.AddMinutes(-1);

            var duplicate = await _context.Notifications.AnyAsync(n =>
                n.UserId == notification.UserId &&
                n.Title == safeTitle &&
                n.Message == safeMessage &&
                n.CreatedAt >= recentCutoff);

            if (duplicate) return false;

            notification.Title = safeTitle.Length > 150 ? safeTitle[..150] : safeTitle;
            notification.Message = safeMessage.Length > 1000 ? safeMessage[..1000] : safeMessage;
            notification.LinkUrl = NormalizeSafeLocalLink(notification.LinkUrl);
            notification.CreatedAt = DateTime.UtcNow;

            _context.Notifications.Add(notification);
            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<int> SendBulkNotificationsAsync(
            IEnumerable<string> recipientUserIds,
            string title,
            string message,
            string? notificationType = null,
            string? linkUrl = null,
            string? createdByUserId = null)
        {
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(message)) return 0;

            var uniqueIds = recipientUserIds
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Select(id => id.Trim())
                .Distinct(StringComparer.Ordinal)
                .ToList();

            if (!uniqueIds.Any()) return 0;

            var safeTitle = title.Trim();
            if (safeTitle.Length > 150) safeTitle = safeTitle[..150];
            var safeMessage = message.Trim();
            if (safeMessage.Length > 1000) safeMessage = safeMessage[..1000];
            var safeLink = NormalizeSafeLocalLink(linkUrl);
            var safeType = string.IsNullOrWhiteSpace(notificationType) ? "General" : notificationType.Trim();
            if (safeType.Length > 50) safeType = safeType[..50];

            var recentCutoff = DateTime.UtcNow.AddMinutes(-1);
            var recentDuplicateUsers = await _context.Notifications
                .Where(n => uniqueIds.Contains(n.UserId) &&
                            n.Title == safeTitle &&
                            n.Message == safeMessage &&
                            n.CreatedAt >= recentCutoff)
                .Select(n => n.UserId)
                .ToHashSetAsync();

            var now = DateTime.UtcNow;
            var added = 0;
            foreach (var uid in uniqueIds)
            {
                if (recentDuplicateUsers.Contains(uid)) continue;

                _context.Notifications.Add(new Notification
                {
                    UserId = uid,
                    Title = safeTitle,
                    Message = safeMessage,
                    NotificationType = safeType,
                    LinkUrl = safeLink,
                    CreatedByUserId = createdByUserId,
                    IsRead = false,
                    CreatedAt = now
                });
                added++;
            }

            if (added > 0)
            {
                await _context.SaveChangesAsync();
            }

            return added;
        }

        public string? NormalizeSafeLocalLink(string? linkUrl)
        {
            if (string.IsNullOrWhiteSpace(linkUrl)) return null;
            var trimmed = linkUrl.Trim();
            if (!trimmed.StartsWith('/') || trimmed.StartsWith("//") || trimmed.StartsWith("/\\") || trimmed.Contains('\r') || trimmed.Contains('\n'))
            {
                return null;
            }
            return trimmed.Length > 300 ? trimmed[..300] : trimmed;
        }
    }
}