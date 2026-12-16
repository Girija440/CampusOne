using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Controllers
{
    [Authorize]
    public class NotificationController : Controller
    {
        private readonly INotificationService _notificationService;
        private readonly IAdminPasswordResetService _adminPasswordResetService;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public NotificationController(
            INotificationService notificationService,
            IAdminPasswordResetService adminPasswordResetService,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _notificationService = notificationService;
            _adminPasswordResetService = adminPasswordResetService;
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index(string? filter = null, string? type = null)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
            {
                return View(Array.Empty<Notification>());
            }

            var notifications = (await _notificationService.GetUserNotificationsAsync(userId)).ToList();
            ViewBag.UnreadCount = notifications.Count(n => !n.IsRead);
            ViewBag.TotalCount = notifications.Count;
            ViewBag.SelectedFilter = string.IsNullOrWhiteSpace(filter) ? "all" : filter.Trim().ToLowerInvariant();
            ViewBag.SelectedType = type;
            ViewBag.AvailableTypes = notifications
                .Select(n => n.NotificationType)
                .Where(t => !string.IsNullOrWhiteSpace(t))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .OrderBy(t => t)
                .ToList();

            if (User.IsInRole("Admin"))
            {
                ViewBag.Classes = await _context.AcademicClasses
                    .Where(c => c.IsActive)
                    .OrderBy(c => c.DisplayOrder == 0 ? int.MaxValue : c.DisplayOrder)
                    .ThenBy(c => c.Name)
                    .ToListAsync();
                ViewBag.Users = await _context.Users
                    .Where(u => u.IsActive)
                    .OrderBy(u => u.FullName)
                    .Take(200)
                    .ToListAsync();
            }

            IEnumerable<Notification> filtered = notifications;
            if (string.Equals(filter, "unread", StringComparison.OrdinalIgnoreCase))
            {
                filtered = filtered.Where(n => !n.IsRead);
            }
            else if (string.Equals(filter, "read", StringComparison.OrdinalIgnoreCase))
            {
                filtered = filtered.Where(n => n.IsRead);
            }

            if (!string.IsNullOrWhiteSpace(type))
            {
                filtered = filtered.Where(n => string.Equals(n.NotificationType, type.Trim(), StringComparison.OrdinalIgnoreCase));
            }

            return View(filtered.ToList());
        }

        [HttpGet]
        public async Task<IActionResult> UnreadSummary()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
            {
                return Unauthorized();
            }

            var count = await _notificationService.GetUnreadCountAsync(userId);
            var recent = await _notificationService.GetRecentUserNotificationsAsync(userId, 6);
            int? pendingResetRequestsCount = User.IsInRole("Admin")
                ? await _adminPasswordResetService.GetPendingRequestCountAsync(HttpContext.RequestAborted)
                : null;

            return Json(new
            {
                unreadCount = count,
                pendingResetRequestsCount,
                items = recent.Select(n => new
                {
                    id = n.Id,
                    title = n.Title,
                    message = n.Message,
                    type = n.NotificationType ?? "General",
                    openUrl = Url.Action(nameof(Open), "Notification", new { id = n.Id }) ?? $"/Notification/Open/{n.Id}",
                    linkUrl = _notificationService.NormalizeSafeLocalLink(n.LinkUrl),
                    isRead = n.IsRead,
                    createdAt = n.CreatedAt.ToLocalTime().ToString("dd MMM, hh:mm tt")
                })
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Open(int id)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
            {
                return Challenge();
            }

            var notification = await _context.Notifications
                .FirstOrDefaultAsync(n => n.Id == id && n.UserId == userId);

            if (notification == null)
            {
                TempData["ErrorMessage"] = "Notification could not be found.";
                return RedirectToAction(nameof(Index));
            }

            if (!notification.IsRead)
            {
                await _notificationService.MarkAsReadAsync(id, userId);
            }

            var safeLink = _notificationService.NormalizeSafeLocalLink(notification.LinkUrl);
            if (!string.IsNullOrWhiteSpace(safeLink))
            {
                return LocalRedirect(safeLink);
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAsRead(int id, string? returnUrl = null)
        {
            var userId = _userManager.GetUserId(User);
            if (!string.IsNullOrEmpty(userId))
            {
                var updated = await _notificationService.MarkAsReadAsync(id, userId);
                if (!updated)
                {
                    TempData["ErrorMessage"] = "Notification could not be found.";
                }
                else
                {
                    TempData["SuccessMessage"] = "Notification marked as read.";
                }
            }

            var safeReturn = _notificationService.NormalizeSafeLocalLink(returnUrl);
            if (!string.IsNullOrWhiteSpace(safeReturn))
            {
                return LocalRedirect(safeReturn);
            }
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAsReadAjax(int id)
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var updated = await _notificationService.MarkAsReadAsync(id, userId);
            if (!updated) return NotFound();

            var count = await _notificationService.GetUnreadCountAsync(userId);
            return Json(new { success = true, unreadCount = count });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAllRead()
        {
            var userId = _userManager.GetUserId(User);
            if (!string.IsNullOrEmpty(userId))
            {
                var count = await _notificationService.MarkAllAsReadAsync(userId);
                TempData["SuccessMessage"] = count > 0
                    ? $"{count} notification(s) marked as read."
                    : "All notifications are already read.";
            }

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkAllReadAjax()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            await _notificationService.MarkAllAsReadAsync(userId);
            return Json(new { success = true, unreadCount = 0 });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Send(
            string targetScope,
            int? classId,
            string? targetUserId,
            string title,
            string message,
            string notificationType,
            string? linkUrl)
        {
            if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(message))
            {
                TempData["ErrorMessage"] = "Notification title and message are required.";
                return RedirectToAction(nameof(Index));
            }

            var recipientIds = new HashSet<string>();
            var scope = (targetScope ?? "All").Trim();

            if (string.Equals(scope, "User", StringComparison.OrdinalIgnoreCase))
            {
                if (!string.IsNullOrWhiteSpace(targetUserId) &&
                    await _context.Users.AnyAsync(u => u.Id == targetUserId && u.IsActive))
                {
                    recipientIds.Add(targetUserId);
                }
            }
            else if (string.Equals(scope, "Class", StringComparison.OrdinalIgnoreCase) && classId.HasValue)
            {
                var students = await _context.Students
                    .Include(s => s.StudentParents)
                        .ThenInclude(sp => sp.Parent)
                    .Where(s => s.IsActive && s.AcademicClassId == classId.Value)
                    .ToListAsync();

                foreach (var st in students)
                {
                    if (!string.IsNullOrWhiteSpace(st.UserId)) recipientIds.Add(st.UserId);
                    foreach (var sp in st.StudentParents)
                    {
                        if (!string.IsNullOrWhiteSpace(sp.Parent?.UserId))
                            recipientIds.Add(sp.Parent.UserId);
                    }
                }
            }
            else if (string.Equals(scope, "All", StringComparison.OrdinalIgnoreCase))
            {
                var allUsers = await _context.Users.Where(u => u.IsActive).Select(u => u.Id).ToListAsync();
                foreach (var id in allUsers) recipientIds.Add(id);
            }
            else
            {
                var roleUsers = await _userManager.GetUsersInRoleAsync(scope);
                foreach (var u in roleUsers.Where(x => x.IsActive)) recipientIds.Add(u.Id);
            }

            if (!recipientIds.Any())
            {
                TempData["WarningMessage"] = "No active recipient accounts matched the selected target.";
                return RedirectToAction(nameof(Index));
            }

            var sent = await _notificationService.SendBulkNotificationsAsync(
                recipientIds,
                title,
                message,
                string.IsNullOrWhiteSpace(notificationType) ? "General" : notificationType,
                linkUrl,
                _userManager.GetUserId(User));

            TempData["SuccessMessage"] = $"Sent notification to {sent} recipient(s).";
            return RedirectToAction(nameof(Index));
        }
    }
}
