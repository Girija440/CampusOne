using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using CampusOne.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Controllers
{
    [Authorize]
    public class DashboardController : Controller
    {
        private readonly IDashboardService _dashboardService;
        private readonly IAnnouncementService _announcementService;
        private readonly IAdmissionService _admissionService;
        private readonly INotificationService _notificationService;
        private readonly IAdminPasswordResetService _adminPasswordResetService;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public DashboardController(
            IDashboardService dashboardService,
            IAnnouncementService announcementService,
            IAdmissionService admissionService,
            INotificationService notificationService,
            IAdminPasswordResetService adminPasswordResetService,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _dashboardService = dashboardService;
            _announcementService = announcementService;
            _admissionService = admissionService;
            _notificationService = notificationService;
            _adminPasswordResetService = adminPasswordResetService;
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var currentUser = await _userManager.GetUserAsync(User);
            ViewData["WelcomeName"] = !string.IsNullOrWhiteSpace(currentUser?.FullName)
                ? currentUser.FullName
                : (User.Identity?.Name ?? "User");

            var today = DateTime.Today;
            var model = new DashboardViewModel
            {
                TotalStudents = await _dashboardService.GetTotalStudentsAsync(),
                TotalTeachers = await _dashboardService.GetTotalTeachersAsync(),
                TotalParents = await _dashboardService.GetTotalParentsAsync(),
                TotalClasses = await _context.AcademicClasses.CountAsync(c => c.IsActive),
                TotalSections = await _context.Sections.CountAsync(s => s.IsActive),
                TotalSubjects = await _context.Subjects.CountAsync(s => s.IsActive),
                TotalStreams = await _context.AcademicGroups.CountAsync(g => g.IsActive),
                AttendanceTodayPresent = await _context.Attendances
                    .CountAsync(a => a.AttendanceDate.Date == today && a.Status == "Present"),
                UpcomingExamsCount = await _context.Exams
                    .CountAsync(e => e.IsPublished && e.EndDate >= today),
                TotalAdmissions = await _dashboardService.GetTotalAdmissionsAsync(),
                PendingAdmissions = await _dashboardService.GetPendingAdmissionsAsync(),
                PendingFees = await _dashboardService.GetPendingFeesAsync()
            };

            var announcements = await _announcementService.GetAllAnnouncementsAsync();
            var roleName = User.IsInRole("Admin") ? "Admin"
                : User.IsInRole("Teacher") ? "Teacher"
                : User.IsInRole("Student") ? "Student"
                : "Parent";

            model.RecentAnnouncements = announcements
                .Where(a => a.IsPublished &&
                    (!a.ExpiryDate.HasValue || a.ExpiryDate.Value.Date >= today) &&
                    (roleName == "Admin" ||
                     string.Equals(a.TargetRole, "All", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(a.TargetRole, roleName, StringComparison.OrdinalIgnoreCase)))
                .OrderByDescending(a => a.CreatedAt)
                .Take(5)
                .Select(a => new DashboardAnnouncementViewModel
                {
                    Title = a.Title,
                    Description = a.Content,
                    Date = a.CreatedAt
                })
                .ToList();

            if (User.IsInRole("Admin"))
            {
                model.PendingPasswordResetRequests = await _adminPasswordResetService.GetPendingRequestCountAsync(HttpContext.RequestAborted);
                if (currentUser != null)
                {
                    model.UnreadNotificationsCount = await _notificationService.GetUnreadCountAsync(currentUser.Id);
                    var recentNotifs = await _notificationService.GetRecentUserNotificationsAsync(currentUser.Id, 5);
                    model.AdminNotifications = recentNotifs.Select(n => new DashboardNotificationItemViewModel
                    {
                        Id = n.Id,
                        Title = n.Title,
                        Message = n.Message,
                        NotificationType = n.NotificationType ?? "General",
                        OpenUrl = Url.Action("Open", "Notification", new { id = n.Id }) ?? $"/Notification/Open/{n.Id}",
                        IsRead = n.IsRead,
                        CreatedAt = n.CreatedAt
                    }).ToList();
                }

                var admissions = await _admissionService.GetAllAdmissionsAsync();
                model.RecentActivities = admissions
                    .Take(5)
                    .Select(a => new DashboardActivityViewModel
                    {
                        Title = $"Admission {a.ApplicationNumber}",
                        Description = $"{a.FirstName} {a.LastName} — {a.Status}",
                        Date = a.SubmittedAt,
                        ActivityType = "Admission"
                    })
                    .ToList();
            }
            else if (currentUser != null)
            {
                var notifications = await _context.Notifications
                    .Where(n => n.UserId == currentUser.Id)
                    .OrderByDescending(n => n.CreatedAt)
                    .Take(5)
                    .ToListAsync();

                model.RecentActivities = notifications.Select(n => new DashboardActivityViewModel
                {
                    Title = n.Title,
                    Description = n.Message,
                    Date = n.CreatedAt,
                    ActivityType = n.NotificationType ?? "Portal"
                }).ToList();
            }

            return View(model);
        }
    }
}
