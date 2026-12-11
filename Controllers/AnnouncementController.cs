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
    public class AnnouncementController : Controller
    {
        private readonly IAnnouncementService _announcementService;
        private readonly INotificationService _notificationService;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public AnnouncementController(
            IAnnouncementService announcementService,
            INotificationService notificationService,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _announcementService = announcementService;
            _notificationService = notificationService;
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var items = await _announcementService.GetAllAnnouncementsAsync();
            if (!User.IsInRole("Admin"))
            {
                var currentRole = User.IsInRole("Teacher") ? "Teacher"
                    : User.IsInRole("Student") ? "Student"
                    : "Parent";

                items = items.Where(a =>
                    a.IsPublished &&
                    (!a.ExpiryDate.HasValue || a.ExpiryDate.Value.Date >= DateTime.Today) &&
                    (string.Equals(a.TargetRole, "All", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(a.TargetRole, currentRole, StringComparison.OrdinalIgnoreCase)));
            }

            var model = items.Select(a => new AnnouncementViewModel
            {
                Id = a.Id,
                Title = a.Title,
                Content = a.Content,
                TargetRole = a.TargetRole,
                CreatedAt = a.CreatedAt,
                ExpiryDate = a.ExpiryDate,
                IsPublished = a.IsPublished
            }).ToList();

            return View(model);
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public IActionResult Create()
        {
            return View(new AnnouncementViewModel
            {
                TargetRole = "All",
                IsPublished = true
            });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(AnnouncementViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var item = new Announcement
            {
                Title = model.Title.Trim(),
                Content = model.Content.Trim(),
                TargetRole = model.TargetRole,
                ExpiryDate = model.ExpiryDate,
                IsPublished = model.IsPublished,
                CreatedByUserId = _userManager.GetUserId(User),
                CreatedAt = DateTime.UtcNow
            };

            await _announcementService.CreateAnnouncementAsync(item);
            if (item.IsPublished)
            {
                await NotifyPublishedAnnouncementAsync(item);
            }
            TempData["SuccessMessage"] = $"Announcement '{item.Title}' saved.";
            return RedirectToAction(nameof(Index));
        }

        private async Task NotifyPublishedAnnouncementAsync(Announcement item)
        {
            var recipients = new List<string>();
            if (string.Equals(item.TargetRole, "All", StringComparison.OrdinalIgnoreCase))
            {
                recipients = await _context.Users.Where(u => u.IsActive).Select(u => u.Id).ToListAsync();
            }
            else
            {
                var roleUsers = await _userManager.GetUsersInRoleAsync(item.TargetRole);
                recipients = roleUsers.Where(u => u.IsActive).Select(u => u.Id).ToList();
            }

            await _notificationService.SendBulkNotificationsAsync(
                recipients,
                $"Announcement: {item.Title}",
                item.Content.Length > 200 ? item.Content[..200] + "..." : item.Content,
                "Announcement",
                "/Announcement",
                _userManager.GetUserId(User));
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var item = await _announcementService.GetAnnouncementByIdAsync(id);
            if (item == null) return NotFound();

            return View(new AnnouncementViewModel
            {
                Id = item.Id,
                Title = item.Title,
                Content = item.Content,
                TargetRole = item.TargetRole,
                ExpiryDate = item.ExpiryDate,
                IsPublished = item.IsPublished
            });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(AnnouncementViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var existing = await _announcementService.GetAnnouncementByIdAsync(model.Id);
            if (existing == null) return NotFound();

            existing.Title = model.Title.Trim();
            existing.Content = model.Content.Trim();
            existing.TargetRole = model.TargetRole;
            existing.ExpiryDate = model.ExpiryDate;
            existing.IsPublished = model.IsPublished;

            await _announcementService.UpdateAnnouncementAsync(existing);
            TempData["SuccessMessage"] = $"Announcement '{existing.Title}' updated.";
            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var deleted = await _announcementService.DeleteAnnouncementAsync(id);
            TempData[deleted ? "SuccessMessage" : "ErrorMessage"] = deleted
                ? "Announcement deleted."
                : "Announcement not found.";
            return RedirectToAction(nameof(Index));
        }
    }
}
