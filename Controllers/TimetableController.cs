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
    public class TimetableController : Controller
    {
        private readonly ITimetableService _timetableService;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        private static readonly string[] DaysOrder =
        {
            "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"
        };

        public TimetableController(
            ITimetableService timetableService,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _timetableService = timetableService;
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            int? classId = null,
            int? sectionId = null,
            int? groupId = null,
            int? studentId = null,
            int? academicYearId = null,
            int? teacherId = null,
            string? dayOfWeek = null)
        {
            var allItems = (await _timetableService.GetAllTimetablesAsync()).ToList();
            IEnumerable<Timetable> filtered = allItems;

            if (academicYearId.HasValue && academicYearId.Value > 0)
            {
                filtered = filtered.Where(t => (t.AcademicYearId ?? t.AcademicClass?.AcademicYearId) == academicYearId.Value);
            }

            if (!string.IsNullOrWhiteSpace(dayOfWeek) && DaysOrder.Contains(dayOfWeek, StringComparer.OrdinalIgnoreCase))
            {
                filtered = filtered.Where(t => string.Equals(t.DayOfWeek, dayOfWeek, StringComparison.OrdinalIgnoreCase));
            }

            if (User.IsInRole("Admin"))
            {
                if (classId.HasValue && classId.Value > 0)
                    filtered = filtered.Where(t => t.AcademicClassId == classId.Value);
                if (groupId.HasValue && groupId.Value > 0)
                    filtered = filtered.Where(t => t.AcademicGroupId == groupId.Value);
                if (sectionId.HasValue && sectionId.Value > 0)
                    filtered = filtered.Where(t => t.SectionId == sectionId.Value);
                if (teacherId.HasValue && teacherId.Value > 0)
                    filtered = filtered.Where(t => t.TeacherId == teacherId.Value);
            }
            else if (User.IsInRole("Teacher"))
            {
                var userId = _userManager.GetUserId(User);
                var email = User.Identity?.Name;
                var teacher = await _context.Teachers.FirstOrDefaultAsync(t => t.UserId == userId || t.Email == email);
                ViewBag.CurrentTeacher = teacher;
                filtered = teacher == null
                    ? Array.Empty<Timetable>()
                    : filtered.Where(t => t.TeacherId == teacher.Id);
            }
            else if (User.IsInRole("Student"))
            {
                var userId = _userManager.GetUserId(User);
                var email = User.Identity?.Name;
                var student = await _context.Students
                    .Include(s => s.AcademicClass)
                    .Include(s => s.Section)
                    .Include(s => s.AcademicGroup)
                    .FirstOrDefaultAsync(s => s.UserId == userId || (email != null && s.Email == email));
                ViewBag.CurrentStudent = student;
                filtered = student == null
                    ? Array.Empty<Timetable>()
                    : filtered.Where(t => t.AcademicClassId == student.AcademicClassId &&
                                          (!student.SectionId.HasValue || t.SectionId == student.SectionId.Value) &&
                                          (!student.AcademicGroupId.HasValue || !t.AcademicGroupId.HasValue || t.AcademicGroupId == student.AcademicGroupId));
            }
            else
            {
                var userId = _userManager.GetUserId(User);
                var email = User.Identity?.Name;
                var parent = await _context.Parents
                    .Include(p => p.StudentParents)
                        .ThenInclude(sp => sp.Student)
                            .ThenInclude(s => s!.AcademicClass)
                    .Include(p => p.StudentParents)
                        .ThenInclude(sp => sp.Student)
                            .ThenInclude(s => s!.Section)
                    .FirstOrDefaultAsync(p => p.UserId == userId || (email != null && p.Email == email));

                var allChildren = parent?.StudentParents
                    .Where(sp => sp.Student != null && sp.Student.IsActive)
                    .Select(sp => sp.Student!)
                    .OrderBy(s => s.FirstName)
                    .ToList() ?? new List<Student>();

                ViewBag.ParentChildren = allChildren;
                var scopedChildren = allChildren;

                if (studentId.HasValue && allChildren.Any(c => c.Id == studentId.Value))
                    scopedChildren = allChildren.Where(c => c.Id == studentId.Value).ToList();

                filtered = filtered.Where(t => scopedChildren.Any(c =>
                    c.AcademicClassId == t.AcademicClassId &&
                    (!c.SectionId.HasValue || c.SectionId.Value == t.SectionId) &&
                    (!c.AcademicGroupId.HasValue || !t.AcademicGroupId.HasValue || c.AcademicGroupId == t.AcademicGroupId)));
            }

            ViewBag.AcademicYears = await _context.AcademicYears
                .OrderByDescending(y => y.IsCurrent)
                .ThenByDescending(y => y.StartDate)
                .ToListAsync();
            ViewBag.Classes = await _context.AcademicClasses
                .Include(c => c.AcademicYear)
                .Where(c => c.IsActive)
                .OrderBy(c => c.DisplayOrder == 0 ? int.MaxValue : c.DisplayOrder)
                .ThenBy(c => c.Name)
                .ToListAsync();
            ViewBag.Groups = await _context.AcademicGroups
                .Include(g => g.AcademicClass)
                .Where(g => g.IsActive)
                .OrderBy(g => g.AcademicClass!.DisplayOrder)
                .ThenBy(g => g.Name)
                .ToListAsync();
            ViewBag.Sections = await _context.Sections
                .Include(s => s.AcademicClass)
                .Include(s => s.AcademicGroup)
                .Where(s => s.IsActive)
                .OrderBy(s => s.AcademicClass!.DisplayOrder)
                .ThenBy(s => s.Name)
                .ToListAsync();
            ViewBag.Teachers = await _context.Teachers
                .Where(t => t.IsActive)
                .OrderBy(t => t.FullName)
                .ToListAsync();
            ViewBag.Days = DaysOrder;
            ViewBag.SelectedAcademicYearId = academicYearId;
            ViewBag.SelectedClassId = classId;
            ViewBag.SelectedGroupId = groupId;
            ViewBag.SelectedSectionId = sectionId;
            ViewBag.SelectedTeacherId = teacherId;
            ViewBag.SelectedDayOfWeek = dayOfWeek;
            ViewBag.SelectedStudentId = studentId;

            var model = filtered
                .OrderBy(t => Array.IndexOf(DaysOrder, t.DayOfWeek) is var idx && idx >= 0 ? idx : 99)
                .ThenBy(t => t.PeriodNumber)
                .ThenBy(t => t.StartTime)
                .Select(t => new TimetableViewModel
                {
                    Id = t.Id,
                    AcademicYearId = t.AcademicYearId ?? t.AcademicClass?.AcademicYearId,
                    AcademicYearName = t.AcademicYear?.Name ?? t.AcademicClass?.AcademicYear?.Name ?? "-",
                    AcademicClassId = t.AcademicClassId,
                    AcademicGroupId = t.AcademicGroupId,
                    SectionId = t.SectionId,
                    SubjectId = t.SubjectId,
                    TeacherId = t.TeacherId,
                    ClassName = t.AcademicClass?.Name ?? "-",
                    GroupName = t.AcademicGroup?.Name ?? t.Section?.AcademicGroup?.Name,
                    SectionName = t.Section?.Name ?? "-",
                    SubjectName = t.Subject?.Name ?? "-",
                    TeacherName = t.Teacher?.FullName ?? "-",
                    DayOfWeek = t.DayOfWeek,
                    PeriodNumber = t.PeriodNumber ?? 1,
                    StartTime = t.StartTime,
                    EndTime = t.EndTime,
                    RoomNumber = t.RoomNumber ?? "-"
                }).ToList();

            return View(model);
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            await PopulateLookupsAsync();
            var defaultYearId = await _context.AcademicYears
                .OrderByDescending(y => y.IsCurrent)
                .ThenByDescending(y => y.StartDate)
                .Select(y => (int?)y.Id)
                .FirstOrDefaultAsync();

            return View(new TimetableViewModel
            {
                AcademicYearId = defaultYearId,
                DayOfWeek = "Monday",
                PeriodNumber = 1,
                StartTime = new TimeSpan(9, 0, 0),
                EndTime = new TimeSpan(9, 45, 0)
            });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(TimetableViewModel model)
        {
            await ValidateHierarchyAsync(model);
            var candidate = MapModel(model);
            if (ModelState.IsValid)
            {
                var conflict = await _timetableService.DetectConflictAsync(candidate);
                if (conflict != null)
                {
                    ModelState.AddModelError(string.Empty, conflict);
                }
            }

            if (!ModelState.IsValid)
            {
                await PopulateLookupsAsync();
                return View(model);
            }

            await _timetableService.CreateTimetableAsync(candidate);
            TempData["SuccessMessage"] = "Timetable entry created and verified for scheduling conflicts.";
            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var entry = await _timetableService.GetTimetableByIdAsync(id);
            if (entry == null) return NotFound();

            await PopulateLookupsAsync();
            return View(new TimetableViewModel
            {
                Id = entry.Id,
                AcademicYearId = entry.AcademicYearId ?? entry.AcademicClass?.AcademicYearId,
                AcademicClassId = entry.AcademicClassId,
                AcademicGroupId = entry.AcademicGroupId,
                SectionId = entry.SectionId,
                SubjectId = entry.SubjectId,
                TeacherId = entry.TeacherId,
                DayOfWeek = entry.DayOfWeek,
                PeriodNumber = entry.PeriodNumber ?? 1,
                StartTime = entry.StartTime,
                EndTime = entry.EndTime,
                RoomNumber = entry.RoomNumber
            });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(TimetableViewModel model)
        {
            var existing = await _timetableService.GetTimetableByIdAsync(model.Id);
            if (existing == null) return NotFound();

            await ValidateHierarchyAsync(model);
            var candidate = MapModel(model);
            if (ModelState.IsValid)
            {
                var conflict = await _timetableService.DetectConflictAsync(candidate);
                if (conflict != null)
                {
                    ModelState.AddModelError(string.Empty, conflict);
                }
            }

            if (!ModelState.IsValid)
            {
                await PopulateLookupsAsync();
                return View(model);
            }

            await _timetableService.UpdateTimetableAsync(candidate);
            TempData["SuccessMessage"] = "Timetable entry updated.";
            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var deleted = await _timetableService.DeleteTimetableAsync(id);
            TempData[deleted ? "SuccessMessage" : "ErrorMessage"] = deleted
                ? "Timetable entry deleted."
                : "Timetable entry not found.";
            return RedirectToAction(nameof(Index));
        }

        private async Task ValidateHierarchyAsync(TimetableViewModel model)
        {
            var academicClass = await _context.AcademicClasses.FirstOrDefaultAsync(c => c.Id == model.AcademicClassId && c.IsActive);
            if (academicClass == null)
            {
                ModelState.AddModelError(nameof(model.AcademicClassId), "Selected standard does not exist or is inactive.");
            }
            else
            {
                if (model.AcademicYearId.HasValue && model.AcademicYearId.Value > 0 && academicClass.AcademicYearId != model.AcademicYearId.Value)
                {
                    ModelState.AddModelError(nameof(model.AcademicClassId), "Selected standard does not belong to the chosen academic year.");
                }
                else
                {
                    model.AcademicYearId = academicClass.AcademicYearId;
                }
            }

            var section = await _context.Sections.FirstOrDefaultAsync(s => s.Id == model.SectionId && s.IsActive);
            if (section == null || section.AcademicClassId != model.AcademicClassId)
            {
                ModelState.AddModelError(nameof(model.SectionId), "Selected section does not belong to the chosen standard.");
            }
            else if (section.AcademicGroupId.HasValue)
            {
                model.AcademicGroupId = section.AcademicGroupId;
            }

            var subject = await _context.Subjects.FirstOrDefaultAsync(s => s.Id == model.SubjectId && s.IsActive);
            if (subject == null || subject.AcademicClassId != model.AcademicClassId)
            {
                ModelState.AddModelError(nameof(model.SubjectId), "Selected subject does not belong to the chosen standard.");
            }
            else if (model.AcademicGroupId.HasValue)
            {
                var inGroup = await _context.AcademicGroupSubjects.AnyAsync(gs =>
                    gs.AcademicGroupId == model.AcademicGroupId.Value && gs.SubjectId == model.SubjectId);
                if (!inGroup)
                {
                    ModelState.AddModelError(nameof(model.SubjectId), "Selected subject is not part of this section's stream / group.");
                }
            }

            if (model.PeriodNumber < 1 || model.PeriodNumber > 12)
            {
                ModelState.AddModelError(nameof(model.PeriodNumber), "Period number must be between 1 and 12.");
            }

            if (string.IsNullOrWhiteSpace(model.DayOfWeek) || !DaysOrder.Contains(model.DayOfWeek.Trim(), StringComparer.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(nameof(model.DayOfWeek), "Please select a valid weekday.");
            }

            var teacherAssigned = await _context.TeacherAssignments.AnyAsync(ta =>
                ta.TeacherId == model.TeacherId &&
                ta.AcademicClassId == model.AcademicClassId &&
                ta.SubjectId == model.SubjectId &&
                (!ta.SectionId.HasValue || ta.SectionId.Value == model.SectionId));

            if (!teacherAssigned)
            {
                ModelState.AddModelError(nameof(model.TeacherId), "Selected teacher is not assigned to this subject and standard/section. Assign the subject under Teachers → Details first.");
            }

            if (model.EndTime <= model.StartTime)
            {
                ModelState.AddModelError(nameof(model.EndTime), "End time must be after start time.");
            }
        }

        private static Timetable MapModel(TimetableViewModel model) => new()
        {
            Id = model.Id,
            AcademicYearId = model.AcademicYearId > 0 ? model.AcademicYearId : null,
            AcademicClassId = model.AcademicClassId,
            AcademicGroupId = model.AcademicGroupId > 0 ? model.AcademicGroupId : null,
            SectionId = model.SectionId,
            SubjectId = model.SubjectId,
            TeacherId = model.TeacherId,
            DayOfWeek = DaysOrder.FirstOrDefault(d => string.Equals(d, model.DayOfWeek?.Trim(), StringComparison.OrdinalIgnoreCase)) ?? (model.DayOfWeek?.Trim() ?? "Monday"),
            PeriodNumber = model.PeriodNumber > 0 ? model.PeriodNumber : 1,
            StartTime = model.StartTime,
            EndTime = model.EndTime,
            RoomNumber = string.IsNullOrWhiteSpace(model.RoomNumber) ? null : model.RoomNumber.Trim()
        };

        private async Task PopulateLookupsAsync()
        {
            ViewBag.AcademicYears = await _context.AcademicYears
                .OrderByDescending(y => y.IsCurrent)
                .ThenByDescending(y => y.StartDate)
                .ToListAsync();
            ViewBag.Classes = await _context.AcademicClasses
                .Include(c => c.AcademicYear)
                .Where(c => c.IsActive)
                .OrderBy(c => c.DisplayOrder == 0 ? int.MaxValue : c.DisplayOrder)
                .ThenBy(c => c.Name)
                .ToListAsync();
            ViewBag.Groups = await _context.AcademicGroups
                .Include(g => g.AcademicClass)
                .Where(g => g.IsActive)
                .OrderBy(g => g.AcademicClass!.DisplayOrder)
                .ThenBy(g => g.Name)
                .ToListAsync();
            ViewBag.Sections = await _context.Sections
                .Include(s => s.AcademicClass)
                .Include(s => s.AcademicGroup)
                .Where(s => s.IsActive)
                .OrderBy(s => s.AcademicClass!.DisplayOrder)
                .ThenBy(s => s.AcademicGroup != null ? s.AcademicGroup.Name : "")
                .ThenBy(s => s.Name)
                .ToListAsync();
            ViewBag.Subjects = await _context.Subjects
                .Include(s => s.AcademicClass)
                .Include(s => s.AcademicGroupSubjects)
                .Where(s => s.IsActive)
                .OrderBy(s => s.AcademicClass!.DisplayOrder)
                .ThenBy(s => s.Name)
                .ToListAsync();
            ViewBag.Teachers = await _context.Teachers.Where(t => t.IsActive).OrderBy(t => t.FullName).ToListAsync();
            ViewBag.TeacherAssignments = await _context.TeacherAssignments
                .Include(ta => ta.Teacher)
                .Include(ta => ta.Subject)
                .Include(ta => ta.AcademicClass)
                .Include(ta => ta.Section)
                .ToListAsync();
            ViewBag.Days = DaysOrder;
        }
    }
}
