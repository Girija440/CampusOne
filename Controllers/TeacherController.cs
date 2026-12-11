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
    [Authorize(Roles = "Admin,Teacher")]
    public class TeacherController : Controller
    {
        private readonly ITeacherService _teacherService;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public TeacherController(
            ITeacherService teacherService,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager)
        {
            _teacherService = teacherService;
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
        }

        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Index(string? search = null, int? classId = null, string? status = null)
        {
            var teachers = await _teacherService.GetAllTeachersAsync();

            var classTeacherSections = await _context.Sections
                .Include(s => s.AcademicClass)
                .Include(s => s.AcademicGroup)
                .Where(s => s.ClassTeacherId != null && s.IsActive)
                .ToListAsync();

            var assignments = await _context.TeacherAssignments
                .Include(a => a.AcademicClass)
                .Include(a => a.Subject)
                .ToListAsync();

            if (classId.HasValue)
            {
                var teacherIdsInClass = classTeacherSections
                    .Where(s => s.AcademicClassId == classId.Value && s.ClassTeacherId.HasValue)
                    .Select(s => s.ClassTeacherId!.Value)
                    .Union(assignments.Where(a => a.AcademicClassId == classId.Value).Select(a => a.TeacherId))
                    .ToHashSet();
                teachers = teachers.Where(t => teacherIdsInClass.Contains(t.Id));
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                if (status.Equals("active", StringComparison.OrdinalIgnoreCase))
                    teachers = teachers.Where(t => t.IsActive);
                else if (status.Equals("inactive", StringComparison.OrdinalIgnoreCase))
                    teachers = teachers.Where(t => !t.IsActive);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var q = search.Trim();
                teachers = teachers.Where(t =>
                    t.FullName.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    t.EmployeeNumber.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    (t.Designation != null && t.Designation.Contains(q, StringComparison.OrdinalIgnoreCase)) ||
                    t.Email.Contains(q, StringComparison.OrdinalIgnoreCase));
            }

            ViewBag.Classes = await _context.AcademicClasses
                .Where(c => c.IsActive)
                .OrderBy(c => c.DisplayOrder == 0 ? int.MaxValue : c.DisplayOrder)
                .ThenBy(c => c.Name)
                .ToListAsync();
            ViewBag.Search = search;
            ViewBag.SelectedClassId = classId;
            ViewBag.SelectedStatus = status;

            var model = teachers.Select(t =>
            {
                var ctList = classTeacherSections
                    .Where(s => s.ClassTeacherId == t.Id)
                    .Select(s => s.AcademicGroup != null
                        ? $"{s.AcademicClass?.Name} ({s.AcademicGroup.Name}) – {s.Name}"
                        : $"{s.AcademicClass?.Name} – {s.Name} Section")
                    .ToList();

                var subSummary = assignments
                    .Where(a => a.TeacherId == t.Id)
                    .Select(a => $"{a.Subject?.Name} ({a.AcademicClass?.Name})")
                    .Distinct()
                    .Take(5)
                    .ToList();

                return new TeacherViewModel
                {
                    Id = t.Id,
                    EmployeeNumber = t.EmployeeNumber,
                    FullName = t.FullName,
                    Email = t.Email,
                    Mobile = t.Mobile,
                    Designation = t.Designation ?? "-",
                    JoiningDate = t.JoiningDate,
                    IsActive = t.IsActive,
                    UserId = t.UserId,
                    ClassTeacherOf = ctList.Any() ? string.Join(", ", ctList) : null,
                    AssignedSubjectsSummary = subSummary
                };
            }).ToList();

            return View(model);
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public IActionResult Create()
        {
            return View(new TeacherViewModel { JoiningDate = DateTime.Today });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(TeacherViewModel model)
        {
            if (string.IsNullOrWhiteSpace(model.TemporaryPassword))
            {
                ModelState.AddModelError(nameof(model.TemporaryPassword), "Temporary password is required to provision teacher login.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var email = model.Email.Trim();
            if (await _userManager.FindByEmailAsync(email) != null ||
                await _context.Teachers.AnyAsync(t => t.Email == email))
            {
                ModelState.AddModelError(nameof(model.Email), "An account or teacher profile with this email already exists.");
                return View(model);
            }

            var user = new ApplicationUser
            {
                UserName = email,
                Email = email,
                FullName = model.FullName.Trim(),
                PhoneNumber = model.Mobile.Trim(),
                IsActive = model.IsActive,
                EmailConfirmed = true,
                MustChangePassword = true,
                CreatedAt = DateTime.UtcNow
            };

            var createUserResult = await _userManager.CreateAsync(user, model.TemporaryPassword!);
            if (!createUserResult.Succeeded)
            {
                foreach (var err in createUserResult.Errors)
                {
                    ModelState.AddModelError(string.Empty, err.Description);
                }
                return View(model);
            }

            if (!await _roleManager.RoleExistsAsync("Teacher"))
            {
                await _roleManager.CreateAsync(new IdentityRole("Teacher"));
            }

            var roleResult = await _userManager.AddToRoleAsync(user, "Teacher");
            if (!roleResult.Succeeded)
            {
                await _userManager.DeleteAsync(user);
                ModelState.AddModelError(string.Empty, "Failed to assign Teacher role.");
                return View(model);
            }

            try
            {
                var employeeNumber = await GenerateNextEmployeeNumberAsync();
                var teacher = new Teacher
                {
                    EmployeeNumber = employeeNumber,
                    FullName = model.FullName.Trim(),
                    Email = email,
                    Mobile = model.Mobile.Trim(),
                    Designation = model.Designation.Trim(),
                    JoiningDate = model.JoiningDate,
                    IsActive = model.IsActive,
                    UserId = user.Id
                };

                await _teacherService.CreateTeacherAsync(teacher);
                TempData["SuccessMessage"] = $"Teacher '{teacher.FullName}' ({teacher.EmployeeNumber}) created and linked to Identity account '{email}'. Temporary password requires update on first sign-in.";
                return RedirectToAction(nameof(Details), new { id = teacher.Id });
            }
            catch (Exception)
            {
                await _userManager.DeleteAsync(user);
                ModelState.AddModelError(string.Empty, "Failed to save teacher record. Identity provisioning was rolled back safely.");
                return View(model);
            }
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var teacher = await _teacherService.GetTeacherByIdAsync(id);
            if (teacher == null) return NotFound();

            ViewBag.Teacher = teacher;
            ViewBag.ClassTeacherSections = await _context.Sections
                .Include(s => s.AcademicClass)
                .Include(s => s.AcademicGroup)
                .Include(s => s.Students)
                .Where(s => s.ClassTeacherId == id && s.IsActive)
                .OrderBy(s => s.AcademicClass!.DisplayOrder)
                .ThenBy(s => s.Name)
                .ToListAsync();
            ViewBag.Assignments = await _context.TeacherAssignments
                .Include(a => a.AcademicYear)
                .Include(a => a.AcademicClass)
                .Include(a => a.AcademicGroup)
                .Include(a => a.Section)
                .Include(a => a.Subject)
                .Where(a => a.TeacherId == id)
                .OrderBy(a => a.AcademicClass!.DisplayOrder)
                .ThenBy(a => a.Subject!.Name)
                .ToListAsync();
            ViewBag.AcademicYears = await _context.AcademicYears.OrderByDescending(y => y.StartDate).ToListAsync();
            ViewBag.Classes = await _context.AcademicClasses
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
            ViewBag.Subjects = await _context.Subjects
                .Include(s => s.AcademicClass)
                .Include(s => s.AcademicGroupSubjects)
                .Where(s => s.IsActive)
                .OrderBy(s => s.AcademicClass!.DisplayOrder)
                .ThenBy(s => s.Name)
                .ToListAsync();

            return View(new TeacherViewModel
            {
                Id = teacher.Id,
                EmployeeNumber = teacher.EmployeeNumber,
                FullName = teacher.FullName,
                Email = teacher.Email,
                Mobile = teacher.Mobile,
                Designation = teacher.Designation ?? "-",
                JoiningDate = teacher.JoiningDate,
                IsActive = teacher.IsActive,
                UserId = teacher.UserId
            });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignSubject(
            int teacherId,
            int academicYearId,
            int academicClassId,
            int? academicGroupId,
            int? sectionId,
            int subjectId)
        {
            var subject = await _context.Subjects.FirstOrDefaultAsync(s => s.Id == subjectId);
            if (subject == null || subject.AcademicClassId != academicClassId)
            {
                TempData["ErrorMessage"] = "Selected subject does not belong to the chosen standard.";
                return RedirectToAction(nameof(Details), new { id = teacherId });
            }

            if (academicGroupId.HasValue)
            {
                var grp = await _context.AcademicGroups.FirstOrDefaultAsync(g => g.Id == academicGroupId.Value && g.AcademicClassId == academicClassId);
                if (grp == null)
                {
                    TempData["ErrorMessage"] = "Selected stream / group does not belong to the chosen standard.";
                    return RedirectToAction(nameof(Details), new { id = teacherId });
                }
                var inGroup = await _context.AcademicGroupSubjects.AnyAsync(gs => gs.AcademicGroupId == grp.Id && gs.SubjectId == subjectId);
                if (!inGroup)
                {
                    TempData["ErrorMessage"] = $"Subject '{subject.Name}' is not mapped to stream '{grp.Name}'.";
                    return RedirectToAction(nameof(Details), new { id = teacherId });
                }
            }

            if (sectionId.HasValue)
            {
                var section = await _context.Sections.FirstOrDefaultAsync(s => s.Id == sectionId.Value);
                if (section == null || section.AcademicClassId != academicClassId)
                {
                    TempData["ErrorMessage"] = "Selected section does not belong to the chosen standard.";
                    return RedirectToAction(nameof(Details), new { id = teacherId });
                }
                if (section.AcademicGroupId.HasValue && !academicGroupId.HasValue)
                {
                    academicGroupId = section.AcademicGroupId;
                }
            }

            var duplicate = await _context.TeacherAssignments.AnyAsync(ta =>
                ta.TeacherId == teacherId &&
                ta.AcademicYearId == academicYearId &&
                ta.AcademicClassId == academicClassId &&
                ta.AcademicGroupId == academicGroupId &&
                ta.SectionId == sectionId &&
                ta.SubjectId == subjectId);

            if (duplicate)
            {
                TempData["ErrorMessage"] = "This standard/stream/subject assignment already exists for the teacher.";
                return RedirectToAction(nameof(Details), new { id = teacherId });
            }

            _context.TeacherAssignments.Add(new TeacherAssignment
            {
                TeacherId = teacherId,
                AcademicYearId = academicYearId,
                AcademicClassId = academicClassId,
                AcademicGroupId = academicGroupId,
                SectionId = sectionId,
                SubjectId = subjectId
            });
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Subject and class assignment saved.";
            return RedirectToAction(nameof(Details), new { id = teacherId });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveAssignment(int id, int teacherId)
        {
            var item = await _context.TeacherAssignments.FirstOrDefaultAsync(a => a.Id == id && a.TeacherId == teacherId);
            if (item != null)
            {
                _context.TeacherAssignments.Remove(item);
                await _context.SaveChangesAsync();
                TempData["SuccessMessage"] = "Assignment removed.";
            }

            return RedirectToAction(nameof(Details), new { id = teacherId });
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var teacher = await _teacherService.GetTeacherByIdAsync(id);
            if (teacher == null) return NotFound();

            return View(new TeacherViewModel
            {
                Id = teacher.Id,
                EmployeeNumber = teacher.EmployeeNumber,
                FullName = teacher.FullName,
                Email = teacher.Email,
                Mobile = teacher.Mobile,
                Designation = teacher.Designation ?? string.Empty,
                JoiningDate = teacher.JoiningDate,
                IsActive = teacher.IsActive,
                UserId = teacher.UserId
            });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(TeacherViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var teacher = await _context.Teachers.FindAsync(model.Id);
            if (teacher == null) return NotFound();

            teacher.FullName = model.FullName.Trim();
            teacher.Mobile = model.Mobile.Trim();
            teacher.Designation = model.Designation.Trim();
            teacher.JoiningDate = model.JoiningDate;
            teacher.IsActive = model.IsActive;
            await _context.SaveChangesAsync();

            if (!string.IsNullOrEmpty(teacher.UserId))
            {
                var user = await _userManager.FindByIdAsync(teacher.UserId);
                if (user != null)
                {
                    user.FullName = teacher.FullName;
                    user.PhoneNumber = teacher.Mobile;
                    user.IsActive = teacher.IsActive;
                    await _userManager.UpdateAsync(user);
                }
            }

            TempData["SuccessMessage"] = $"Updated teacher '{teacher.FullName}'.";
            return RedirectToAction(nameof(Details), new { id = teacher.Id });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            var teacher = await _context.Teachers.FindAsync(id);
            if (teacher == null) return NotFound();

            teacher.IsActive = !teacher.IsActive;
            await _context.SaveChangesAsync();

            if (!string.IsNullOrEmpty(teacher.UserId))
            {
                var user = await _userManager.FindByIdAsync(teacher.UserId);
                if (user != null)
                {
                    user.IsActive = teacher.IsActive;
                    await _userManager.UpdateAsync(user);
                }
            }

            TempData["SuccessMessage"] = $"Teacher '{teacher.FullName}' is now {(teacher.IsActive ? "Active" : "Inactive")}.";
            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "Teacher")]
        [HttpGet]
        public async Task<IActionResult> MyClasses()
        {
            var userId = _userManager.GetUserId(User);
            var userEmail = User.Identity?.Name;
            var teacher = await _context.Teachers
                .FirstOrDefaultAsync(t => t.UserId == userId || t.Email == userEmail);

            if (teacher == null)
            {
                ViewBag.ClassTeacherSections = Array.Empty<Section>();
                ViewBag.ClassStudents = Array.Empty<Student>();
                return View(Array.Empty<TeacherAssignment>());
            }

            var classTeacherSections = await _context.Sections
                .Include(s => s.AcademicClass)
                .Include(s => s.AcademicGroup)
                .Include(s => s.Students)
                .Where(s => s.ClassTeacherId == teacher.Id && s.IsActive)
                .OrderBy(s => s.AcademicClass!.DisplayOrder)
                .ThenBy(s => s.Name)
                .ToListAsync();

            var assignments = await _context.TeacherAssignments
                .Include(a => a.AcademicYear)
                .Include(a => a.AcademicClass)
                .Include(a => a.AcademicGroup)
                .Include(a => a.Section)
                .Include(a => a.Subject)
                .Where(a => a.TeacherId == teacher.Id)
                .OrderBy(a => a.AcademicClass!.DisplayOrder)
                .ThenBy(a => a.Subject!.Name)
                .ToListAsync();

            var ttPairs = await _context.Timetables
                .Where(t => t.TeacherId == teacher.Id)
                .Select(t => new { t.AcademicClassId, t.SectionId })
                .ToListAsync();

            var scopePairs = new HashSet<(int ClassId, int? SectionId)>();
            foreach (var sec in classTeacherSections)
                scopePairs.Add((sec.AcademicClassId, sec.Id));
            foreach (var a in assignments)
                scopePairs.Add((a.AcademicClassId, a.SectionId));
            foreach (var tt in ttPairs)
                scopePairs.Add((tt.AcademicClassId, tt.SectionId));

            var classIds = scopePairs.Select(p => p.ClassId).Distinct().ToList();
            var candidateStudents = await _context.Students
                .Include(s => s.AcademicClass)
                .Include(s => s.AcademicGroup)
                .Include(s => s.Section)
                    .ThenInclude(sec => sec!.ClassTeacher)
                .Where(s => s.IsActive && classIds.Contains(s.AcademicClassId))
                .OrderBy(s => s.AcademicClass!.DisplayOrder)
                .ThenBy(s => s.Section!.Name)
                .ThenBy(s => s.FirstName)
                .ToListAsync();

            var visibleStudents = candidateStudents
                .Where(s => scopePairs.Contains((s.AcademicClassId, null)) || scopePairs.Contains((s.AcademicClassId, s.SectionId)))
                .ToList();

            ViewBag.Teacher = teacher;
            ViewBag.ClassTeacherSections = classTeacherSections;
            ViewBag.ClassStudents = visibleStudents;

            return View(assignments);
        }

        private async Task<string> GenerateNextEmployeeNumberAsync()
        {
            var year = DateTime.UtcNow.Year;
            var prefix = $"EMP-{year}-";
            var existing = await _context.Teachers
                .Where(t => t.EmployeeNumber.StartsWith(prefix))
                .Select(t => t.EmployeeNumber)
                .ToListAsync();

            var maxSeq = 0;
            foreach (var code in existing)
            {
                if (int.TryParse(code.Substring(prefix.Length), out var num) && num > maxSeq)
                {
                    maxSeq = num;
                }
            }

            return $"{prefix}{(maxSeq + 1):D4}";
        }
    }
}
