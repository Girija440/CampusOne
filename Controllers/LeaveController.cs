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
    public class LeaveController : Controller
    {
        private readonly ILeaveService _leaveService;
        private readonly IPortalUserResolver _portalResolver;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public LeaveController(
            ILeaveService leaveService,
            IPortalUserResolver portalResolver,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _leaveService = leaveService;
            _portalResolver = portalResolver;
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = _userManager.GetUserId(User);
            IEnumerable<LeaveRequest> items;

            if (User.IsInRole("Admin"))
            {
                items = await _leaveService.GetAllLeaveRequestsAsync();
            }
            else if (User.IsInRole("Teacher"))
            {
                var scope = await _portalResolver.ResolveCurrentTeacherScopeAsync(User);
                var all = await _leaveService.GetAllLeaveRequestsAsync();
                var allowedApplicantUserIds = scope == null
                    ? new HashSet<string>()
                    : await GetScopedApplicantUserIdsAsync(scope);

                items = all.Where(l =>
                    l.UserId == userId ||
                    ((l.ApplicantRole == "Student" || l.ApplicantRole == "Parent") && allowedApplicantUserIds.Contains(l.UserId)));
            }
            else
            {
                items = string.IsNullOrEmpty(userId)
                    ? Array.Empty<LeaveRequest>()
                    : await _leaveService.GetUserLeaveRequestsAsync(userId);
            }

            var model = items.Select(l => new LeaveRequestViewModel
            {
                Id = l.Id,
                UserId = l.UserId,
                ApplicantRole = l.ApplicantRole,
                Reason = l.Reason,
                Description = l.Description,
                StartDate = l.StartDate,
                EndDate = l.EndDate,
                Status = l.Status,
                ReviewRemarks = l.ReviewRemarks,
                CreatedAt = l.CreatedAt
            }).ToList();

            ViewBag.CurrentUserId = userId;
            return View(model);
        }

        [HttpGet]
        public IActionResult Apply()
        {
            return View(new LeaveRequestViewModel
            {
                StartDate = DateTime.Today,
                EndDate = DateTime.Today.AddDays(1)
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Apply(LeaveRequestViewModel model)
        {
            if (model.EndDate < model.StartDate)
            {
                ModelState.AddModelError(nameof(model.EndDate), "End date must be on or after start date.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId)) return Challenge();

            var role = User.IsInRole("Admin") ? "Admin"
                : User.IsInRole("Teacher") ? "Teacher"
                : User.IsInRole("Student") ? "Student"
                : "Parent";

            var leave = new LeaveRequest
            {
                UserId = userId,
                ApplicantRole = role,
                Reason = model.Reason.Trim(),
                Description = string.IsNullOrWhiteSpace(model.Description) ? model.Reason.Trim() : model.Description.Trim(),
                StartDate = model.StartDate,
                EndDate = model.EndDate,
                Status = "Pending",
                CreatedAt = DateTime.UtcNow
            };

            await _leaveService.CreateLeaveRequestAsync(leave);
            TempData["SuccessMessage"] = "Leave request submitted successfully.";
            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "Admin,Teacher")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Review(int id, string status, string? reviewRemarks)
        {
            if (status != "Approved" && status != "Rejected")
            {
                TempData["ErrorMessage"] = "Invalid decision status.";
                return RedirectToAction(nameof(Index));
            }

            var leave = await _context.LeaveRequests.FindAsync(id);
            if (leave == null) return NotFound();

            if (!User.IsInRole("Admin"))
            {
                if (leave.ApplicantRole != "Student" && leave.ApplicantRole != "Parent")
                {
                    return Forbid();
                }

                var scope = await _portalResolver.ResolveCurrentTeacherScopeAsync(User);
                if (scope == null)
                {
                    return Forbid();
                }

                var allowedApplicantUserIds = await GetScopedApplicantUserIdsAsync(scope);
                if (!allowedApplicantUserIds.Contains(leave.UserId))
                {
                    return Forbid();
                }
            }

            if (leave.Status != "Pending")
            {
                TempData["ErrorMessage"] = "This leave request has already been reviewed.";
                return RedirectToAction(nameof(Index));
            }

            leave.Status = status;
            leave.ReviewedByUserId = _userManager.GetUserId(User);
            leave.ReviewedAt = DateTime.UtcNow;
            leave.ReviewRemarks = string.IsNullOrWhiteSpace(reviewRemarks) ? null : reviewRemarks.Trim();

            _context.Notifications.Add(new Notification
            {
                UserId = leave.UserId,
                Title = $"Leave Request {status}",
                Message = $"Your leave request ({leave.Reason}) from {leave.StartDate:dd MMM} to {leave.EndDate:dd MMM yyyy} was {status}.",
                NotificationType = "Leave",
                LinkUrl = "/Leave",
                CreatedByUserId = _userManager.GetUserId(User),
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Leave request marked as {status}.";
            return RedirectToAction(nameof(Index));
        }

        private async Task<HashSet<string>> GetScopedApplicantUserIdsAsync(TeacherScope scope)
        {
            var classStudents = await _context.Students
                .Include(s => s.StudentParents)
                    .ThenInclude(sp => sp.Parent)
                .Where(s => s.IsActive && scope.ClassIds.Contains(s.AcademicClassId))
                .ToListAsync();

            var allowedUserIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (var st in classStudents.Where(scope.CoversStudent))
            {
                if (!string.IsNullOrWhiteSpace(st.UserId))
                {
                    allowedUserIds.Add(st.UserId);
                }

                foreach (var sp in st.StudentParents)
                {
                    if (!string.IsNullOrWhiteSpace(sp.Parent?.UserId))
                    {
                        allowedUserIds.Add(sp.Parent.UserId);
                    }
                }
            }

            return allowedUserIds;
        }
    }
}
