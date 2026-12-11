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
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public AttendanceController(
            IAttendanceService attendanceService,
            INotificationService notificationService,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _attendanceService = attendanceService;
            _notificationService = notificationService;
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
                var classIds = await GetTeacherClassIdsAsync();
                query = query.Where(a => a.Student != null && classIds.Contains(a.Student.AcademicClassId));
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
                ViewBag.Sections = await _context.Sections
                    .Include(s => s.AcademicClass)
                    .Include(s => s.AcademicGroup)
                    .Where(s => s.IsActive && classIds.Contains(s.AcademicClassId))
                    .OrderBy(s => s.AcademicClass!.DisplayOrder)
                    .ThenBy(s => s.Name)
                    .ToListAsync();
            }
            else if (User.IsInRole("Student"))
            {
                var userId = _userManager.GetUserId(User);
                var email = User.Identity?.Name;
                var student = await _context.Students.FirstOrDefaultAsync(s => s.UserId == userId || (email != null && s.Email == email));
                query = student == null
                    ? query.Where(a => false)
                    : query.Where(a => a.StudentId == student.Id);
            }
            else
            {
                var userId = _userManager.GetUserId(User);
                var email = User.Identity?.Name;
                var parent = await _context.Parents
                    .Include(p => p.StudentParents)
                    .FirstOrDefaultAsync(p => p.UserId == userId || (email != null && p.Email == email));
                var childIds = parent?.StudentParents.Select(sp => sp.StudentId).ToList() ?? new List<int>();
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
            var allowedClassIds = isAdmin ? new List<int>() : await GetTeacherClassIdsAsync();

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
            ViewBag.Sections = isAdmin
                ? await _context.Sections
                    .Include(s => s.AcademicClass)
                    .Include(s => s.AcademicGroup)
                    .Where(s => s.IsActive)
                    .OrderBy(s => s.AcademicClass!.DisplayOrder)
                    .ThenBy(s => s.Name)
                    .ToListAsync()
                : await _context.Sections
                    .Include(s => s.AcademicClass)
                    .Include(s => s.AcademicGroup)
                    .Where(s => s.IsActive && allowedClassIds.Contains(s.AcademicClassId))
                    .OrderBy(s => s.AcademicClass!.DisplayOrder)
                    .ThenBy(s => s.Name)
                    .ToListAsync();

            var vm = new AttendanceViewModel
            {
                AttendanceDate = selectedDate,
                AcademicClassId = academicClassId ?? 0,
                SectionId = sectionId ?? 0
            };

            if (academicClassId.HasValue && academicClassId.Value > 0)
            {
                if (!isAdmin && !allowedClassIds.Contains(academicClassId.Value))
                {
                    return Forbid();
                }

                var studentsQuery = _context.Students
                    .Where(s => s.IsActive && s.AcademicClassId == academicClassId.Value);
                if (sectionId.HasValue && sectionId.Value > 0)
                {
                    studentsQuery = studentsQuery.Where(s => s.SectionId == sectionId.Value);
                }

                var students = await studentsQuery.OrderBy(s => s.FirstName).ToListAsync();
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
            if (!User.IsInRole("Admin"))
            {
                var allowedClassIds = await GetTeacherClassIdsAsync();
                if (!allowedClassIds.Contains(academicClassId)) return Forbid();
            }

            if (studentIds.Length == 0 || studentIds.Length != statuses.Length)
            {
                TempData["ErrorMessage"] = "No students selected to mark attendance.";
                return RedirectToAction(nameof(Mark), new { date = attendanceDate.ToString("yyyy-MM-dd"), academicClassId, sectionId });
            }

            var targetDate = attendanceDate.Date;
            var markerId = _userManager.GetUserId(User);
            var allowedStatuses = new[] { "Present", "Absent", "Late", "Excused" };

            await using var transaction = await _context.Database.BeginTransactionAsync();
            for (int i = 0; i < studentIds.Length; i++)
            {
                var sid = studentIds[i];
                var status = allowedStatuses.Contains(statuses[i]) ? statuses[i] : "Present";
                var note = remarks != null && i < remarks.Length ? remarks[i]?.Trim() : null;

                var existing = await _context.Attendances
                    .FirstOrDefaultAsync(a => a.StudentId == sid && a.AttendanceDate.Date == targetDate);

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
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            var flaggedIds = new List<(int StudentId, string Status)>();
            for (int i = 0; i < studentIds.Length; i++)
            {
                var stStatus = allowedStatuses.Contains(statuses[i]) ? statuses[i] : "Present";
                if (stStatus is "Absent" or "Late")
                {
                    flaggedIds.Add((studentIds[i], stStatus));
                }
            }

            if (flaggedIds.Any())
            {
                var lookupIds = flaggedIds.Select(x => x.StudentId).Distinct().ToList();
                var flaggedStudents = await _context.Students
                    .Include(s => s.StudentParents)
                        .ThenInclude(sp => sp.Parent)
                    .Where(s => lookupIds.Contains(s.Id))
                    .ToListAsync();

                foreach (var entry in flaggedIds)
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

        private async Task<List<int>> GetTeacherClassIdsAsync()
        {
            var userId = _userManager.GetUserId(User);
            var email = User.Identity?.Name;
            var teacher = await _context.Teachers.FirstOrDefaultAsync(t => t.UserId == userId || t.Email == email);
            if (teacher == null) return new List<int>();

            var classTeacherClassIds = await _context.Sections
                .Where(s => s.ClassTeacherId == teacher.Id && s.IsActive)
                .Select(s => s.AcademicClassId)
                .Distinct()
                .ToListAsync();

            var assigned = await _context.TeacherAssignments
                .Where(ta => ta.TeacherId == teacher.Id)
                .Select(ta => ta.AcademicClassId)
                .Distinct()
                .ToListAsync();

            var timetable = await _context.Timetables
                .Where(t => t.TeacherId == teacher.Id)
                .Select(t => t.AcademicClassId)
                .Distinct()
                .ToListAsync();

            return classTeacherClassIds.Union(assigned).Union(timetable).Distinct().ToList();
        }
    }
}
