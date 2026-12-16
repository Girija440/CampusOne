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
    public class AttendanceController : Controller
    {
        private readonly IAttendanceService _attendanceService;
        private readonly INotificationService _notificationService;
        private readonly IPortalUserResolver _portalResolver;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public AttendanceController(
            IAttendanceService attendanceService,
            INotificationService notificationService,
            IPortalUserResolver portalResolver,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _attendanceService = attendanceService;
            _notificationService = notificationService;
            _portalResolver = portalResolver;
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index(DateTime? date, int? academicClassId, int? sectionId, int? studentId = null)
        {
            var selectedDate = date?.Date ?? DateTime.Today;
            var vm = new AttendanceViewModel
            {
                AttendanceDate = selectedDate,
                AcademicClassId = academicClassId ?? 0,
                SectionId = sectionId ?? 0
            };

            var query = _context.Attendances
                .Include(a => a.Student)
                    .ThenInclude(s => s!.AcademicClass)
                .Include(a => a.Student)
                    .ThenInclude(s => s!.AcademicGroup)
                .Include(a => a.Student)
                    .ThenInclude(s => s!.Section)
                .AsQueryable();

            if (User.IsInRole("Admin"))
            {
                if (date.HasValue)
                    query = query.Where(a => a.AttendanceDate.Date == selectedDate);
                if (academicClassId.HasValue && academicClassId.Value > 0)
                    query = query.Where(a => a.Student != null && a.Student.AcademicClassId == academicClassId.Value);
                if (sectionId.HasValue && sectionId.Value > 0)
                    query = query.Where(a => a.Student != null && a.Student.SectionId == sectionId.Value);

                ViewBag.Classes = await _context.AcademicClasses
                    .Where(c => c.IsActive)
                    .OrderBy(c => c.DisplayOrder == 0 ? int.MaxValue : c.DisplayOrder)
                    .ThenBy(c => c.Name)
                    .ToListAsync();
                ViewBag.Sections = await _context.Sections
                    .Include(s => s.AcademicClass)
                    .Include(s => s.AcademicGroup)
                    .Where(s => s.IsActive)
                    .OrderBy(s => s.AcademicClass!.DisplayOrder)
                    .ThenBy(s => s.Name)
                    .ToListAsync();
            }
            else if (User.IsInRole("Teacher"))
            {
                var scope = await _portalResolver.ResolveCurrentTeacherScopeAsync(User);
                var classIds = scope?.ClassIds ?? new HashSet<int>();
                var allowedStudents = (await _context.Students
                    .Where(s => s.IsActive && classIds.Contains(s.AcademicClassId))
                    .Select(s => new { s.Id, s.AcademicClassId, s.AcademicGroupId, s.SectionId })
                    .ToListAsync())
                    .Where(s => scope != null && (
                        scope.GroupSectionPairs.Contains((s.AcademicClassId, null, null))
                        || scope.GroupSectionPairs.Contains((s.AcademicClassId, s.AcademicGroupId, null))
                        || (s.SectionId.HasValue && (scope.SectionPairs.Contains((s.AcademicClassId, s.SectionId.Value))
                            || scope.GroupSectionPairs.Contains((s.AcademicClassId, s.AcademicGroupId, s.SectionId.Value))))))
                    .Select(s => s.Id)
                    .ToHashSet();

                query = query.Where(a => allowedStudents.Contains(a.StudentId));
                if (date.HasValue)
                    query = query.Where(a => a.AttendanceDate.Date == selectedDate);
                if (academicClassId.HasValue && academicClassId.Value > 0)
                    query = query.Where(a => a.Student != null && a.Student.AcademicClassId == academicClassId.Value);
                if (sectionId.HasValue && sectionId.Value > 0)
                    query = query.Where(a => a.Student != null && a.Student.SectionId == sectionId.Value);

                ViewBag.Classes = await _context.AcademicClasses
                    .Where(c => c.IsActive && classIds.Contains(c.Id))
                    .OrderBy(c => c.DisplayOrder == 0 ? int.MaxValue : c.DisplayOrder)
                    .ThenBy(c => c.Name)
                    .ToListAsync();
                var allSections = await _context.Sections
                    .Include(s => s.AcademicClass)
                    .Include(s => s.AcademicGroup)
                    .Where(s => s.IsActive && classIds.Contains(s.AcademicClassId))
                    .OrderBy(s => s.AcademicClass!.DisplayOrder)
                    .ThenBy(s => s.Name)
                    .ToListAsync();
                ViewBag.Sections = scope == null
                    ? new List<Section>()
                    : allSections.Where(s => scope.CoversSection(s.AcademicClassId, s.Id)).ToList();
            }
            else if (User.IsInRole("Student"))
            {
                var student = await _portalResolver.ResolveStudentAsync(User, activeOnly: true, includeHierarchy: false);
                query = student == null
                    ? query.Where(a => false)
                    : query.Where(a => a.StudentId == student.Id);
            }
            else
            {
                var childIds = await _portalResolver.ResolveAccessibleStudentIdsAsync(User, activeOnly: true);
                if (studentId.HasValue && childIds.Contains(studentId.Value))
                    query = query.Where(a => a.StudentId == studentId.Value);
                else
                    query = query.Where(a => childIds.Contains(a.StudentId));
            }

            var records = await query
                .OrderByDescending(a => a.AttendanceDate)
                .ThenBy(a => a.Student!.FirstName)
                .ToListAsync();

            vm.Students = records.Select(r => new AttendanceStudentItem
            {
                StudentId = r.StudentId,
                StudentName = r.Student != null ? $"{r.Student.FirstName} {r.Student.LastName}" : "-",
                AdmissionNumber = $"{r.Student?.AdmissionNumber ?? "-"} ({r.AttendanceDate:dd MMM yyyy})",
                Status = r.Status,
                Remarks = r.Remarks
            }).ToList();

            return View(vm);
        }

        [Authorize(Roles = "Admin,Teacher")]
        [HttpGet]
        public async Task<IActionResult> Mark(DateTime? date, int? academicClassId, int? sectionId)
        {
            var selectedDate = date?.Date ?? DateTime.Today;
            var isAdmin = User.IsInRole("Admin");
            var scope = isAdmin ? null : await _portalResolver.ResolveCurrentTeacherScopeAsync(User);
            var allowedClassIds = scope?.ClassIds ?? new HashSet<int>();

            ViewBag.Classes = isAdmin
                ? await _context.AcademicClasses
                    .Where(c => c.IsActive)
                    .OrderBy(c => c.DisplayOrder == 0 ? int.MaxValue : c.DisplayOrder)
                    .ThenBy(c => c.Name)
                    .ToListAsync()
                : await _context.AcademicClasses
                    .Where(c => c.IsActive && allowedClassIds.Contains(c.Id))
                    .OrderBy(c => c.DisplayOrder == 0 ? int.MaxValue : c.DisplayOrder)
                    .ThenBy(c => c.Name)
                    .ToListAsync();

            var activeSections = await _context.Sections
                .Include(s => s.AcademicClass)
                .Include(s => s.AcademicGroup)
                .Where(s => s.IsActive && (isAdmin || allowedClassIds.Contains(s.AcademicClassId)))
                .OrderBy(s => s.AcademicClass!.DisplayOrder)
                .ThenBy(s => s.Name)
                .ToListAsync();

            ViewBag.Sections = isAdmin
                ? activeSections
                : (scope == null ? new List<Section>() : activeSections.Where(s => scope.CoversSection(s.AcademicClassId, s.Id)).ToList());

            var vm = new AttendanceViewModel
            {
                AttendanceDate = selectedDate,
                AcademicClassId = academicClassId ?? 0,
                SectionId = sectionId ?? 0
            };

            if (academicClassId.HasValue && academicClassId.Value > 0)
            {
                if (sectionId.HasValue && sectionId.Value > 0)
                {
                    var validSection = await _context.Sections
                        .AnyAsync(s => s.Id == sectionId.Value && s.AcademicClassId == academicClassId.Value && s.IsActive);
                    if (!validSection)
                    {
                        TempData["ErrorMessage"] = "Selected section does not belong to the chosen standard.";
                        return View(vm);
                    }
                }

                if (!isAdmin && (scope == null || !scope.CoversSection(academicClassId.Value, sectionId is > 0 ? sectionId : null)))
                {
                    return Forbid();
                }

                var studentsQuery = _context.Students
                    .Where(s => s.IsActive && s.AcademicClassId == academicClassId.Value);
                if (sectionId.HasValue && sectionId.Value > 0)
                {
                    studentsQuery = studentsQuery.Where(s => s.SectionId == sectionId.Value);
                }

                var candidateStudents = await studentsQuery.OrderBy(s => s.FirstName).ToListAsync();
                var students = isAdmin
                    ? candidateStudents
                    : candidateStudents.Where(s => scope!.CoversStudent(s)).ToList();

                var studentIds = students.Select(s => s.Id).ToList();
                var existing = await _context.Attendances
                    .Where(a => a.AttendanceDate.Date == selectedDate && studentIds.Contains(a.StudentId))
                    .ToDictionaryAsync(a => a.StudentId);

                vm.Students = students.Select(s =>
                {
                    existing.TryGetValue(s.Id, out var att);
                    return new AttendanceStudentItem
                    {
                        StudentId = s.Id,
                        StudentName = $"{s.FirstName} {s.LastName}",
                        AdmissionNumber = s.AdmissionNumber,
                        Status = att?.Status ?? "Present",
                        Remarks = att?.Remarks
                    };
                }).ToList();
            }

            return View(vm);
        }

        [Authorize(Roles = "Admin,Teacher")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Mark(
            DateTime attendanceDate,
            int academicClassId,
            int sectionId,
            int[] studentIds,
            string[] statuses,
            string?[] remarks)
        {
            var isAdmin = User.IsInRole("Admin");
            TeacherScope? scope = null;

            if (academicClassId <= 0)
            {
                TempData["ErrorMessage"] = "Please select a valid standard.";
                return RedirectToAction(nameof(Mark), new { date = attendanceDate.ToString("yyyy-MM-dd") });
            }

            if (sectionId > 0)
            {
                var sectionValid = await _context.Sections
                    .AnyAsync(s => s.Id == sectionId && s.AcademicClassId == academicClassId && s.IsActive);
                if (!sectionValid)
                {
                    return Forbid();
                }
            }

            if (!isAdmin)
            {
                scope = await _portalResolver.ResolveCurrentTeacherScopeAsync(User);
                if (scope == null || !scope.CoversSection(academicClassId, sectionId > 0 ? sectionId : null))
                {
                    return Forbid();
                }
            }

            if (studentIds == null || statuses == null || studentIds.Length == 0 || studentIds.Length != statuses.Length)
            {
                TempData["ErrorMessage"] = "No valid students selected to mark attendance.";
                return RedirectToAction(nameof(Mark), new { date = attendanceDate.ToString("yyyy-MM-dd"), academicClassId, sectionId });
            }

            var targetDate = attendanceDate.Date;
            if (targetDate > DateTime.Today.AddDays(1) || targetDate < DateTime.Today.AddYears(-2))
            {
                TempData["ErrorMessage"] = "Attendance date is outside the permitted academic range.";
                return RedirectToAction(nameof(Mark), new { academicClassId, sectionId });
            }

            if (studentIds.Distinct().Count() != studentIds.Length)
            {
                TempData["ErrorMessage"] = "Duplicate student entries are not permitted in a single attendance submission.";
                return RedirectToAction(nameof(Mark), new { date = targetDate.ToString("yyyy-MM-dd"), academicClassId, sectionId });
            }

            var allowedStatuses = new HashSet<string>(StringComparer.Ordinal) { "Present", "Absent", "Late", "Excused" };
            if (statuses.Any(s => string.IsNullOrWhiteSpace(s) || !allowedStatuses.Contains(s)))
            {
                TempData["ErrorMessage"] = "Submitted attendance contains an invalid status value.";
                return RedirectToAction(nameof(Mark), new { date = targetDate.ToString("yyyy-MM-dd"), academicClassId, sectionId });
            }

            // Strictly validate every submitted StudentId belongs to the chosen class/section and teacher scope
            var validStudentEntities = await _context.Students
                .Where(s => s.IsActive &&
                            s.AcademicClassId == academicClassId &&
                            (sectionId <= 0 || s.SectionId == sectionId) &&
                            studentIds.Contains(s.Id))
                .ToListAsync();

            var validIds = isAdmin
                ? validStudentEntities.Select(s => s.Id).ToHashSet()
                : validStudentEntities.Where(s => scope!.CoversStudent(s)).Select(s => s.Id).ToHashSet();

            if (validIds.Count != studentIds.Length)
            {
                return Forbid();
            }

            var markerId = _portalResolver.GetUserId(User);
            var changedFlaggedIds = new List<(int StudentId, string Status)>();

            await using var transaction = await _context.Database.BeginTransactionAsync();
            for (int i = 0; i < studentIds.Length; i++)
            {
                var sid = studentIds[i];
                var status = statuses[i];
                var note = remarks != null && i < remarks.Length ? remarks[i]?.Trim() : null;

                var existing = await _context.Attendances
                    .FirstOrDefaultAsync(a => a.StudentId == sid && a.AttendanceDate.Date == targetDate);

                var statusChanged = existing == null || !string.Equals(existing.Status, status, StringComparison.Ordinal);

                if (existing == null)
                {
                    _context.Attendances.Add(new Attendance
                    {
                        StudentId = sid,
                        AttendanceDate = targetDate,
                        Status = status,
                        Remarks = string.IsNullOrWhiteSpace(note) ? null : note,
                        MarkedByUserId = markerId,
                        CreatedAt = DateTime.UtcNow
                    });
                }
                else
                {
                    existing.Status = status;
                    existing.Remarks = string.IsNullOrWhiteSpace(note) ? null : note;
                    existing.MarkedByUserId = markerId;
                }

                if (statusChanged && (status is "Absent" or "Late"))
                {
                    changedFlaggedIds.Add((sid, status));
                }
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            if (changedFlaggedIds.Any())
            {
                var lookupIds = changedFlaggedIds.Select(x => x.StudentId).Distinct().ToList();
                var flaggedStudents = await _context.Students
                    .Include(s => s.StudentParents)
                        .ThenInclude(sp => sp.Parent)
                    .Where(s => lookupIds.Contains(s.Id))
                    .ToListAsync();

                foreach (var entry in changedFlaggedIds)
                {
                    var st = flaggedStudents.FirstOrDefault(s => s.Id == entry.StudentId);
                    if (st == null) continue;
                    var recipients = new HashSet<string>();
                    if (!string.IsNullOrWhiteSpace(st.UserId)) recipients.Add(st.UserId);
                    foreach (var sp in st.StudentParents)
                    {
                        if (!string.IsNullOrWhiteSpace(sp.Parent?.UserId))
                            recipients.Add(sp.Parent.UserId);
                    }

                    await _notificationService.SendBulkNotificationsAsync(
                        recipients,
                        $"Attendance Alert: {st.FirstName} {st.LastName} ({entry.Status})",
                        $"{st.FirstName} {st.LastName} was marked '{entry.Status}' on {targetDate:dd MMM yyyy}.",
                        "Attendance",
                        "/Attendance",
                        markerId);
                }
            }

            TempData["SuccessMessage"] = $"Attendance saved for {studentIds.Length} student(s) on {targetDate:dd MMM yyyy}.";
            return RedirectToAction(nameof(Index), new { date = targetDate.ToString("yyyy-MM-dd"), academicClassId, sectionId });
        }
    }
}
