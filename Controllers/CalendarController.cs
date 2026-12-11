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
    public class CalendarController : Controller
    {
        private readonly ICalendarService _calendarService;
        private readonly INotificationService _notificationService;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public static readonly string[] Categories =
        {
            "Holidays",
            "Examinations",
            "Parent-Teacher Meetings",
            "School Events",
            "Assignment Deadlines",
            "Important Academic Dates",
            "Other Events"
        };

        public CalendarController(
            ICalendarService calendarService,
            INotificationService notificationService,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _calendarService = calendarService;
            _notificationService = notificationService;
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index(int? year = null, int? month = null, string? category = null, int? classId = null)
        {
            var targetDate = new DateTime(
                year.HasValue && year.Value is >= 2000 and <= 2100 ? year.Value : DateTime.Today.Year,
                month.HasValue && month.Value is >= 1 and <= 12 ? month.Value : DateTime.Today.Month,
                1);
            var monthStart = targetDate;
            var monthEnd = targetDate.AddMonths(1).AddDays(-1);

            var role = ResolveRole();
            var scopedClassIds = await ResolveScopedClassIdsAsync(role);

            var events = (await _calendarService.GetAllEventsAsync()).AsEnumerable();
            if (role != "Admin")
            {
                events = events.Where(e =>
                    e.IsActive &&
                    (string.Equals(e.TargetRole, "All", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(e.TargetRole, role, StringComparison.OrdinalIgnoreCase)) &&
                    (!e.AcademicClassId.HasValue || scopedClassIds.Contains(e.AcademicClassId.Value)));
            }

            if (classId.HasValue && classId.Value > 0)
            {
                events = events.Where(e => !e.AcademicClassId.HasValue || e.AcademicClassId.Value == classId.Value);
            }

            var displayItems = events.Select(e => new CalendarDisplayItemViewModel
            {
                EventId = e.Id,
                SourceType = "AcademicEvent",
                SourceUrl = Url.Action(nameof(Details), new { id = e.Id }),
                Title = e.Title,
                Description = e.Description,
                Category = e.Category,
                StartDate = e.StartDate.Date,
                EndDate = e.EndDate.Date,
                IsAllDay = e.IsAllDay,
                Location = e.Location,
                TargetRole = e.TargetRole,
                ClassName = e.AcademicClass?.Name,
                IsActive = e.IsActive
            }).ToList();

            // Integrate published Exams & active Assignment Deadlines into the school calendar
            var examsQuery = _context.Exams
                .Include(ex => ex.AcademicClass)
                .Where(ex => ex.IsPublished);

            if (role != "Admin")
                examsQuery = examsQuery.Where(ex => scopedClassIds.Contains(ex.AcademicClassId));
            if (classId.HasValue && classId.Value > 0)
                examsQuery = examsQuery.Where(ex => ex.AcademicClassId == classId.Value);

            foreach (var ex in await examsQuery.ToListAsync())
            {
                displayItems.Add(new CalendarDisplayItemViewModel
                {
                    SourceType = "Exam",
                    SourceUrl = $"/Exam/Details/{ex.Id}",
                    Title = $"{ex.ExamName} ({ex.AcademicClass?.Name ?? "-"})",
                    Category = "Examinations",
                    StartDate = ex.StartDate.Date,
                    EndDate = ex.EndDate.Date,
                    IsAllDay = true,
                    ClassName = ex.AcademicClass?.Name,
                    TargetRole = "Class",
                    IsActive = true
                });
            }

            var assignQuery = _context.Assignments
                .Include(a => a.AcademicClass)
                .Include(a => a.Subject)
                .Where(a => a.IsActive);

            if (role == "Teacher")
            {
                var teacher = await ResolveCurrentTeacherAsync();
                assignQuery = teacher != null ? assignQuery.Where(a => a.TeacherId == teacher.Id) : assignQuery.Where(a => false);
            }
            else if (role != "Admin")
            {
                assignQuery = assignQuery.Where(a => scopedClassIds.Contains(a.AcademicClassId));
            }
            if (classId.HasValue && classId.Value > 0)
                assignQuery = assignQuery.Where(a => a.AcademicClassId == classId.Value);

            foreach (var a in await assignQuery.ToListAsync())
            {
                displayItems.Add(new CalendarDisplayItemViewModel
                {
                    SourceType = "Assignment",
                    SourceUrl = $"/Assignment/Details/{a.Id}",
                    Title = $"Due: {a.Title} ({a.Subject?.Name ?? "-"})",
                    Category = "Assignment Deadlines",
                    StartDate = a.DueDate.Date,
                    EndDate = a.DueDate.Date,
                    IsAllDay = true,
                    ClassName = a.AcademicClass?.Name,
                    TargetRole = "Class",
                    IsActive = true
                });
            }

            if (!string.IsNullOrWhiteSpace(category))
            {
                displayItems = displayItems
                    .Where(i => string.Equals(i.Category, category.Trim(), StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            var vm = new AcademicCalendarViewModel
            {
                Year = targetDate.Year,
                Month = targetDate.Month,
                SelectedCategory = category,
                SelectedClassId = classId,
                MonthItems = displayItems
                    .Where(i => i.StartDate <= monthEnd && i.EndDate >= monthStart)
                    .OrderBy(i => i.StartDate)
                    .ThenBy(i => i.Title)
                    .ToList(),
                UpcomingItems = displayItems
                    .Where(i => i.EndDate >= DateTime.Today)
                    .OrderBy(i => i.StartDate)
                    .Take(15)
                    .ToList()
            };

            ViewBag.Categories = Categories;
            ViewBag.Classes = role == "Admin"
                ? await _context.AcademicClasses.Where(c => c.IsActive).OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name).ToListAsync()
                : await _context.AcademicClasses.Where(c => c.IsActive && scopedClassIds.Contains(c.Id)).OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name).ToListAsync();

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var ev = await _calendarService.GetEventByIdAsync(id);
            if (ev == null) return NotFound();

            var role = ResolveRole();
            if (role != "Admin")
            {
                if (!ev.IsActive) return Forbid();
                var roleMatches = string.Equals(ev.TargetRole, "All", StringComparison.OrdinalIgnoreCase) ||
                                  string.Equals(ev.TargetRole, role, StringComparison.OrdinalIgnoreCase);
                if (!roleMatches) return Forbid();

                if (ev.AcademicClassId.HasValue)
                {
                    var scopedClasses = await ResolveScopedClassIdsAsync(role);
                    if (!scopedClasses.Contains(ev.AcademicClassId.Value)) return Forbid();
                }
            }

            return View(ev);
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var defaultYearId = await _context.AcademicYears
                .OrderByDescending(y => y.IsCurrent)
                .ThenByDescending(y => y.StartDate)
                .Select(y => (int?)y.Id)
                .FirstOrDefaultAsync();

            await PopulateAdminLookupsAsync();
            return View(new AcademicEventFormViewModel
            {
                AcademicYearId = defaultYearId,
                StartDate = DateTime.Today,
                EndDate = DateTime.Today,
                IsAllDay = true,
                TargetRole = "All",
                Category = "School Events",
                IsActive = true
            });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(AcademicEventFormViewModel model)
        {
            await ValidateEventAsync(model);
            if (!ModelState.IsValid)
            {
                await PopulateAdminLookupsAsync();
                return View(model);
            }

            var ev = new AcademicEvent
            {
                Title = model.Title.Trim(),
                Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
                Category = model.Category.Trim(),
                StartDate = model.StartDate.Date,
                EndDate = model.EndDate.Date,
                IsAllDay = model.IsAllDay,
                Location = string.IsNullOrWhiteSpace(model.Location) ? null : model.Location.Trim(),
                TargetRole = model.TargetRole.Trim(),
                AcademicYearId = model.AcademicYearId > 0 ? model.AcademicYearId : null,
                AcademicClassId = model.AcademicClassId > 0 ? model.AcademicClassId : null,
                IsActive = model.IsActive,
                CreatedByUserId = _userManager.GetUserId(User)
            };

            await _calendarService.CreateEventAsync(ev);

            if (ev.IsActive)
            {
                await NotifyCalendarEventAsync(ev);
            }

            TempData["SuccessMessage"] = $"Calendar event '{ev.Title}' added.";
            return RedirectToAction(nameof(Index), new { year = ev.StartDate.Year, month = ev.StartDate.Month });
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var ev = await _calendarService.GetEventByIdAsync(id);
            if (ev == null) return NotFound();

            await PopulateAdminLookupsAsync();
            return View(new AcademicEventFormViewModel
            {
                Id = ev.Id,
                Title = ev.Title,
                Description = ev.Description,
                Category = ev.Category,
                StartDate = ev.StartDate,
                EndDate = ev.EndDate,
                IsAllDay = ev.IsAllDay,
                Location = ev.Location,
                TargetRole = ev.TargetRole,
                AcademicYearId = ev.AcademicYearId,
                AcademicClassId = ev.AcademicClassId,
                IsActive = ev.IsActive
            });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(AcademicEventFormViewModel model)
        {
            var existing = await _calendarService.GetEventByIdAsync(model.Id);
            if (existing == null) return NotFound();

            await ValidateEventAsync(model);
            if (!ModelState.IsValid)
            {
                await PopulateAdminLookupsAsync();
                return View(model);
            }

            await _calendarService.UpdateEventAsync(new AcademicEvent
            {
                Id = model.Id,
                Title = model.Title.Trim(),
                Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
                Category = model.Category.Trim(),
                StartDate = model.StartDate.Date,
                EndDate = model.EndDate.Date,
                IsAllDay = model.IsAllDay,
                Location = string.IsNullOrWhiteSpace(model.Location) ? null : model.Location.Trim(),
                TargetRole = model.TargetRole.Trim(),
                AcademicYearId = model.AcademicYearId > 0 ? model.AcademicYearId : null,
                AcademicClassId = model.AcademicClassId > 0 ? model.AcademicClassId : null,
                IsActive = model.IsActive
            });

            TempData["SuccessMessage"] = $"Calendar event '{model.Title.Trim()}' updated.";
            return RedirectToAction(nameof(Index), new { year = model.StartDate.Year, month = model.StartDate.Month });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            var ev = await _calendarService.GetEventByIdAsync(id);
            if (ev == null) return NotFound();

            await _calendarService.SetEventActiveAsync(id, !ev.IsActive);
            TempData["SuccessMessage"] = ev.IsActive
                ? $"Event '{ev.Title}' deactivated."
                : $"Event '{ev.Title}' reactivated.";
            return RedirectToAction(nameof(Index), new { year = ev.StartDate.Year, month = ev.StartDate.Month });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var deleted = await _calendarService.DeleteEventAsync(id);
            TempData[deleted ? "SuccessMessage" : "ErrorMessage"] = deleted
                ? "Calendar event deleted."
                : "Calendar event not found.";
            return RedirectToAction(nameof(Index));
        }

        private async Task ValidateEventAsync(AcademicEventFormViewModel model)
        {
            if (model.EndDate.Date < model.StartDate.Date)
            {
                ModelState.AddModelError(nameof(model.EndDate), "End date must be on or after start date.");
            }

            if (!Categories.Contains(model.Category?.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(nameof(model.Category), "Please select a valid event category.");
            }

            var validRoles = new[] { "All", "Admin", "Teacher", "Parent", "Student" };
            if (!validRoles.Contains(model.TargetRole?.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(nameof(model.TargetRole), "Please select a valid audience.");
            }

            if (model.AcademicYearId.HasValue && model.AcademicYearId.Value > 0 &&
                !await _context.AcademicYears.AnyAsync(y => y.Id == model.AcademicYearId.Value))
            {
                ModelState.AddModelError(nameof(model.AcademicYearId), "Selected academic year was not found.");
            }

            if (model.AcademicClassId.HasValue && model.AcademicClassId.Value > 0 &&
                !await _context.AcademicClasses.AnyAsync(c => c.Id == model.AcademicClassId.Value && c.IsActive))
            {
                ModelState.AddModelError(nameof(model.AcademicClassId), "Selected standard was not found.");
            }
        }

        private async Task NotifyCalendarEventAsync(AcademicEvent ev)
        {
            var recipientIds = new HashSet<string>();

            if (ev.AcademicClassId.HasValue)
            {
                if (ev.TargetRole is "All" or "Student" or "Parent")
                {
                    var classStudents = await _context.Students
                        .Include(s => s.StudentParents)
                            .ThenInclude(sp => sp.Parent)
                        .Where(s => s.IsActive && s.AcademicClassId == ev.AcademicClassId.Value)
                        .ToListAsync();

                    foreach (var st in classStudents)
                    {
                        if (ev.TargetRole is "All" or "Student" && !string.IsNullOrWhiteSpace(st.UserId))
                            recipientIds.Add(st.UserId);
                        if (ev.TargetRole is "All" or "Parent")
                        {
                            foreach (var sp in st.StudentParents)
                            {
                                if (!string.IsNullOrWhiteSpace(sp.Parent?.UserId))
                                    recipientIds.Add(sp.Parent.UserId);
                            }
                        }
                    }
                }

                if (ev.TargetRole is "All" or "Teacher")
                {
                    var classTeachers = await _context.Teachers
                        .Where(t => t.IsActive && !string.IsNullOrEmpty(t.UserId) &&
                            (_context.TeacherAssignments.Any(ta => ta.TeacherId == t.Id && ta.AcademicClassId == ev.AcademicClassId.Value) ||
                             _context.Sections.Any(sec => sec.ClassTeacherId == t.Id && sec.AcademicClassId == ev.AcademicClassId.Value)))
                        .Select(t => t.UserId!)
                        .ToListAsync();
                    foreach (var uid in classTeachers) recipientIds.Add(uid);
                }
            }
            else if (string.Equals(ev.TargetRole, "All", StringComparison.OrdinalIgnoreCase))
            {
                foreach (var uid in await _context.Users.Where(u => u.IsActive).Select(u => u.Id).ToListAsync())
                    recipientIds.Add(uid);
            }
            else
            {
                foreach (var u in (await _userManager.GetUsersInRoleAsync(ev.TargetRole)).Where(x => x.IsActive))
                    recipientIds.Add(u.Id);
            }

            if (recipientIds.Any())
            {
                var dateRange = ev.StartDate.Date == ev.EndDate.Date
                    ? ev.StartDate.ToString("dd MMM yyyy")
                    : $"{ev.StartDate:dd MMM} – {ev.EndDate:dd MMM yyyy}";

                await _notificationService.SendBulkNotificationsAsync(
                    recipientIds,
                    $"Calendar ({ev.Category}): {ev.Title}",
                    $"Scheduled for {dateRange}{(string.IsNullOrWhiteSpace(ev.Location) ? "" : $" at {ev.Location}")}.",
                    "Calendar",
                    $"/Calendar?year={ev.StartDate.Year}&month={ev.StartDate.Month}",
                    _userManager.GetUserId(User));
            }
        }

        private string ResolveRole()
        {
            if (User.IsInRole("Admin")) return "Admin";
            if (User.IsInRole("Teacher")) return "Teacher";
            if (User.IsInRole("Student")) return "Student";
            return "Parent";
        }

        private async Task<Teacher?> ResolveCurrentTeacherAsync()
        {
            var userId = _userManager.GetUserId(User);
            var email = User.Identity?.Name;
            return await _context.Teachers.FirstOrDefaultAsync(t => t.UserId == userId || (email != null && t.Email == email));
        }

        private async Task<List<int>> ResolveScopedClassIdsAsync(string role)
        {
            if (role == "Admin")
            {
                return await _context.AcademicClasses.Where(c => c.IsActive).Select(c => c.Id).ToListAsync();
            }

            var userId = _userManager.GetUserId(User);
            var email = User.Identity?.Name;

            if (role == "Teacher")
            {
                var teacher = await ResolveCurrentTeacherAsync();
                if (teacher == null) return new List<int>();
                return await _context.TeacherAssignments.Where(ta => ta.TeacherId == teacher.Id).Select(ta => ta.AcademicClassId)
                    .Union(_context.Timetables.Where(t => t.TeacherId == teacher.Id).Select(t => t.AcademicClassId))
                    .Union(_context.Sections.Where(s => s.ClassTeacherId == teacher.Id).Select(s => s.AcademicClassId))
                    .Distinct()
                    .ToListAsync();
            }

            if (role == "Student")
            {
                return await _context.Students
                    .Where(s => s.IsActive && (s.UserId == userId || (email != null && s.Email == email)))
                    .Select(s => s.AcademicClassId)
                    .Distinct()
                    .ToListAsync();
            }

            var parent = await _context.Parents
                .Include(p => p.StudentParents)
                    .ThenInclude(sp => sp.Student)
                .FirstOrDefaultAsync(p => p.UserId == userId || (email != null && p.Email == email));

            return parent?.StudentParents
                .Where(sp => sp.Student != null && sp.Student.IsActive)
                .Select(sp => sp.Student!.AcademicClassId)
                .Distinct()
                .ToList() ?? new List<int>();
        }

        private async Task PopulateAdminLookupsAsync()
        {
            ViewBag.Categories = Categories;
            ViewBag.AcademicYears = await _context.AcademicYears
                .OrderByDescending(y => y.IsCurrent)
                .ThenByDescending(y => y.StartDate)
                .ToListAsync();
            ViewBag.Classes = await _context.AcademicClasses
                .Where(c => c.IsActive)
                .OrderBy(c => c.DisplayOrder == 0 ? int.MaxValue : c.DisplayOrder)
                .ThenBy(c => c.Name)
                .ToListAsync();
        }
    }
}

