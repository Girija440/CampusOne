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
    public class StudentController : Controller
    {
        private readonly IStudentService _studentService;
        private readonly IAcademicService _academicService;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public StudentController(
            IStudentService studentService,
            IAcademicService academicService,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager)
        {
            _studentService = studentService;
            _academicService = academicService;
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
        }

        public async Task<IActionResult> Index(
            string? search = null,
            int? classId = null,
            int? sectionId = null,
            int? groupId = null,
            string? status = null)
        {
            var students = await _studentService.GetAllStudentsAsync();

            if (!User.IsInRole("Admin"))
            {
                var scope = await GetTeacherStudentScopeAsync();
                students = students.Where(s => IsStudentInScope(s, scope));
            }

            if (classId.HasValue)
                students = students.Where(s => s.AcademicClassId == classId.Value);
            if (sectionId.HasValue)
                students = students.Where(s => s.SectionId == sectionId.Value);
            if (groupId.HasValue)
                students = students.Where(s => s.AcademicGroupId == groupId.Value);

            if (!string.IsNullOrWhiteSpace(status))
            {
                if (status.Equals("active", StringComparison.OrdinalIgnoreCase))
                    students = students.Where(s => s.IsActive);
                else if (status.Equals("inactive", StringComparison.OrdinalIgnoreCase))
                    students = students.Where(s => !s.IsActive);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var q = search.Trim();
                students = students.Where(s =>
                    $"{s.FirstName} {s.LastName}".Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    s.AdmissionNumber.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                    s.StudentParents.Any(sp => sp.Parent != null && sp.Parent.FullName.Contains(q, StringComparison.OrdinalIgnoreCase)));
            }

            await PopulateFormLookupsAsync();
            ViewBag.Search = search;
            ViewBag.SelectedClassId = classId;
            ViewBag.SelectedSectionId = sectionId;
            ViewBag.SelectedGroupId = groupId;
            ViewBag.SelectedStatus = status;

            var model = students.Select(s => new StudentViewModel
            {
                Id = s.Id,
                AdmissionNumber = s.AdmissionNumber,
                FirstName = s.FirstName,
                LastName = s.LastName,
                DateOfBirth = s.DateOfBirth,
                Gender = s.Gender,
                Email = s.Email,
                AcademicClassId = s.AcademicClassId,
                AcademicGroupId = s.AcademicGroupId,
                SectionId = s.SectionId ?? 0,
                ClassName = s.AcademicClass?.Name ?? "-",
                GroupName = s.AcademicGroup?.Name,
                SectionName = s.Section?.Name ?? "-",
                ClassTeacherName = s.Section?.ClassTeacher?.FullName ?? "-",
                EnrollmentDate = s.EnrollmentDate,
                IsActive = s.IsActive,
                ParentName = s.StudentParents.FirstOrDefault()?.Parent?.FullName ?? "-"
            }).ToList();

            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> Create()
        {
            await PopulateFormLookupsAsync();
            return View(new StudentViewModel
            {
                EnrollmentDate = DateTime.Today,
                DateOfBirth = new DateTime(2014, 1, 1)
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(StudentViewModel model)
        {
            var isAdmin = User.IsInRole("Admin");

            if (!isAdmin)
            {
                var scope = await GetTeacherStudentScopeAsync();
                if (!scope.ClassIds.Contains(model.AcademicClassId))
                {
                    ModelState.AddModelError(nameof(model.AcademicClassId), "You may only add students to standards assigned to you.");
                }
            }

            var selectedClass = await _context.AcademicClasses.FirstOrDefaultAsync(c => c.Id == model.AcademicClassId);
            if (selectedClass == null)
            {
                ModelState.AddModelError(nameof(model.AcademicClassId), "Selected standard does not exist.");
            }

            var section = await _context.Sections.FirstOrDefaultAsync(s => s.Id == model.SectionId);
            if (section == null || section.AcademicClassId != model.AcademicClassId)
            {
                ModelState.AddModelError(nameof(model.SectionId), "Selected section does not belong to the chosen standard.");
            }
            else if (section.AcademicGroupId.HasValue && !model.AcademicGroupId.HasValue)
            {
                model.AcademicGroupId = section.AcademicGroupId;
            }

            if (selectedClass != null && selectedClass.IsHigherSecondary)
            {
                var classHasActiveGroups = await _context.AcademicGroups.AnyAsync(g => g.AcademicClassId == selectedClass.Id && g.IsActive);
                if (classHasActiveGroups && !model.AcademicGroupId.HasValue)
                {
                    ModelState.AddModelError(nameof(model.AcademicGroupId), "Please select a stream / group for 11th or 12th Standard.");
                }
            }

            if (model.AcademicGroupId.HasValue)
            {
                var grp = await _context.AcademicGroups.FirstOrDefaultAsync(g => g.Id == model.AcademicGroupId.Value && g.AcademicClassId == model.AcademicClassId);
                if (grp == null)
                {
                    ModelState.AddModelError(nameof(model.AcademicGroupId), "Selected stream / group does not belong to the chosen standard.");
                }
                else if (section != null && section.AcademicGroupId.HasValue && section.AcademicGroupId.Value != grp.Id)
                {
                    ModelState.AddModelError(nameof(model.SectionId), "Selected section belongs to a different stream / group.");
                }
            }

            var wantsStudentLogin = !string.IsNullOrWhiteSpace(model.Email) || !string.IsNullOrWhiteSpace(model.TemporaryPassword);
            if (wantsStudentLogin)
            {
                if (string.IsNullOrWhiteSpace(model.Email))
                {
                    ModelState.AddModelError(nameof(model.Email), "Student email is required when creating a student login account.");
                }
                if (string.IsNullOrWhiteSpace(model.TemporaryPassword))
                {
                    ModelState.AddModelError(nameof(model.TemporaryPassword), "Temporary password is required when creating a student login account.");
                }
            }

            if (!ModelState.IsValid)
            {
                await PopulateFormLookupsAsync();
                return View(model);
            }

            ApplicationUser? createdStudentUser = null;
            if (wantsStudentLogin)
            {
                var email = model.Email!.Trim();
                if (await _userManager.FindByEmailAsync(email) != null ||
                    await _context.Students.AnyAsync(s => s.Email == email))
                {
                    ModelState.AddModelError(nameof(model.Email), "An account with this student email already exists.");
                    await PopulateFormLookupsAsync();
                    return View(model);
                }

                createdStudentUser = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    FullName = $"{model.FirstName.Trim()} {model.LastName.Trim()}",
                    IsActive = model.IsActive,
                    EmailConfirmed = true,
                    MustChangePassword = true,
                    CreatedAt = DateTime.UtcNow
                };

                var userResult = await _userManager.CreateAsync(createdStudentUser, model.TemporaryPassword!);
                if (!userResult.Succeeded)
                {
                    foreach (var err in userResult.Errors)
                    {
                        ModelState.AddModelError(string.Empty, err.Description);
                    }
                    await PopulateFormLookupsAsync();
                    return View(model);
                }

                if (!await _roleManager.RoleExistsAsync("Student"))
                {
                    await _roleManager.CreateAsync(new IdentityRole("Student"));
                }

                var roleRes = await _userManager.AddToRoleAsync(createdStudentUser, "Student");
                if (!roleRes.Succeeded)
                {
                    await _userManager.DeleteAsync(createdStudentUser);
                    ModelState.AddModelError(string.Empty, "Failed to assign Student role.");
                    await PopulateFormLookupsAsync();
                    return View(model);
                }
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var admissionNumber = await GenerateNextStudentNumberAsync();
                var student = new Student
                {
                    AdmissionId = null,
                    AdmissionNumber = admissionNumber,
                    FirstName = model.FirstName.Trim(),
                    LastName = model.LastName.Trim(),
                    DateOfBirth = model.DateOfBirth,
                    Gender = model.Gender.Trim(),
                    Email = string.IsNullOrWhiteSpace(model.Email) ? null : model.Email.Trim(),
                    UserId = createdStudentUser?.Id,
                    AcademicClassId = model.AcademicClassId,
                    AcademicGroupId = model.AcademicGroupId,
                    SectionId = model.SectionId,
                    EnrollmentDate = model.EnrollmentDate == default ? DateTime.Today : model.EnrollmentDate,
                    IsActive = model.IsActive
                };

                _context.Students.Add(student);
                await _context.SaveChangesAsync();

                // Link existing Parent OR create/find guardian if parent details entered
                if (model.ExistingParentId.HasValue && model.ExistingParentId.Value > 0)
                {
                    var parent = await _context.Parents.FindAsync(model.ExistingParentId.Value);
                    if (parent != null)
                    {
                        _context.StudentParents.Add(new StudentParent
                        {
                            StudentId = student.Id,
                            ParentId = parent.Id,
                            Relationship = string.IsNullOrWhiteSpace(model.ParentRelationship) ? "Parent" : model.ParentRelationship.Trim(),
                            IsPrimaryGuardian = true
                        });
                        await _context.SaveChangesAsync();
                    }
                }
                else if (!string.IsNullOrWhiteSpace(model.ParentName) && !string.IsNullOrWhiteSpace(model.ParentMobile))
                {
                    var parentEmail = string.IsNullOrWhiteSpace(model.ParentEmail) ? null : model.ParentEmail.Trim();
                    var parentMobile = model.ParentMobile.Trim();
                    var parent = await _context.Parents.FirstOrDefaultAsync(p =>
                        (parentEmail != null && p.Email == parentEmail) || p.Mobile == parentMobile);

                    if (parent == null)
                    {
                        string? linkedParentUserId = null;
                        if (parentEmail != null)
                        {
                            var parentUser = await _userManager.FindByEmailAsync(parentEmail);
                            linkedParentUserId = parentUser?.Id;
                        }

                        parent = new Parent
                        {
                            FullName = model.ParentName.Trim(),
                            Mobile = parentMobile,
                            Email = parentEmail,
                            UserId = linkedParentUserId
                        };
                        _context.Parents.Add(parent);
                        await _context.SaveChangesAsync();
                    }

                    _context.StudentParents.Add(new StudentParent
                    {
                        StudentId = student.Id,
                        ParentId = parent.Id,
                        Relationship = string.IsNullOrWhiteSpace(model.ParentRelationship) ? "Parent" : model.ParentRelationship.Trim(),
                        IsPrimaryGuardian = true
                    });
                    await _context.SaveChangesAsync();
                }

                await transaction.CommitAsync();
                TempData["SuccessMessage"] = $"Student '{student.FirstName} {student.LastName}' ({student.AdmissionNumber}) saved to CampusOneDB.";
                return RedirectToAction(nameof(Details), new { id = student.Id });
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                if (createdStudentUser != null)
                {
                    await _userManager.DeleteAsync(createdStudentUser);
                }

                ModelState.AddModelError(string.Empty, "Unable to save student record. All changes were rolled back cleanly.");
                await PopulateFormLookupsAsync();
                return View(model);
            }
        }

        public async Task<IActionResult> Details(int id)
        {
            var student = await _studentService.GetStudentByIdAsync(id);
            if (student == null) return NotFound();

            if (!User.IsInRole("Admin"))
            {
                var scope = await GetTeacherStudentScopeAsync();
                if (!IsStudentInScope(student, scope))
                {
                    return Forbid();
                }
            }

            var applicableSubjects = await _academicService.GetApplicableSubjectsAsync(student.AcademicClassId, student.AcademicGroupId);
            var primaryParent = student.StudentParents.FirstOrDefault()?.Parent;
            var model = new StudentViewModel
            {
                Id = student.Id,
                AdmissionNumber = student.AdmissionNumber,
                FirstName = student.FirstName,
                LastName = student.LastName,
                DateOfBirth = student.DateOfBirth,
                Gender = student.Gender,
                Email = student.Email,
                AcademicClassId = student.AcademicClassId,
                AcademicGroupId = student.AcademicGroupId,
                SectionId = student.SectionId ?? 0,
                ClassName = student.AcademicClass?.Name ?? "-",
                GroupName = student.AcademicGroup?.Name,
                SectionName = student.Section?.Name ?? "-",
                ClassTeacherName = student.Section?.ClassTeacher?.FullName ?? "Unassigned",
                ApplicableSubjects = applicableSubjects.Select(s => string.IsNullOrWhiteSpace(s.SubjectCode) ? s.Name : $"{s.Name} ({s.SubjectCode})").ToList(),
                EnrollmentDate = student.EnrollmentDate,
                IsActive = student.IsActive,
                UserId = student.UserId,
                ParentName = primaryParent?.FullName ?? "-",
                ParentMobile = primaryParent?.Mobile ?? "-",
                ParentEmail = primaryParent?.Email ?? "-"
            };

            return View(model);
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var student = await _studentService.GetStudentByIdAsync(id);
            if (student == null) return NotFound();

            await PopulateFormLookupsAsync();
            var primarySp = student.StudentParents.FirstOrDefault();

            return View(new StudentViewModel
            {
                Id = student.Id,
                AdmissionNumber = student.AdmissionNumber,
                FirstName = student.FirstName,
                LastName = student.LastName,
                DateOfBirth = student.DateOfBirth,
                Gender = student.Gender,
                Email = student.Email,
                AcademicClassId = student.AcademicClassId,
                AcademicGroupId = student.AcademicGroupId,
                SectionId = student.SectionId ?? 0,
                EnrollmentDate = student.EnrollmentDate,
                IsActive = student.IsActive,
                ExistingParentId = primarySp?.ParentId,
                ParentRelationship = primarySp?.Relationship ?? "Parent"
            });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(StudentViewModel model)
        {
            var selectedClass = await _context.AcademicClasses.FirstOrDefaultAsync(c => c.Id == model.AcademicClassId);
            if (selectedClass == null)
            {
                ModelState.AddModelError(nameof(model.AcademicClassId), "Selected standard does not exist.");
            }

            var section = await _context.Sections.FirstOrDefaultAsync(s => s.Id == model.SectionId);
            if (section == null || section.AcademicClassId != model.AcademicClassId)
            {
                ModelState.AddModelError(nameof(model.SectionId), "Selected section does not belong to the chosen standard.");
            }
            else if (section.AcademicGroupId.HasValue && !model.AcademicGroupId.HasValue)
            {
                model.AcademicGroupId = section.AcademicGroupId;
            }

            if (selectedClass != null && selectedClass.IsHigherSecondary)
            {
                var classHasActiveGroups = await _context.AcademicGroups.AnyAsync(g => g.AcademicClassId == selectedClass.Id && g.IsActive);
                if (classHasActiveGroups && !model.AcademicGroupId.HasValue)
                {
                    ModelState.AddModelError(nameof(model.AcademicGroupId), "Please select a stream / group for 11th or 12th Standard.");
                }
            }

            if (model.AcademicGroupId.HasValue)
            {
                var grp = await _context.AcademicGroups.FirstOrDefaultAsync(g => g.Id == model.AcademicGroupId.Value && g.AcademicClassId == model.AcademicClassId);
                if (grp == null)
                {
                    ModelState.AddModelError(nameof(model.AcademicGroupId), "Selected stream / group does not belong to the chosen standard.");
                }
                else if (section != null && section.AcademicGroupId.HasValue && section.AcademicGroupId.Value != grp.Id)
                {
                    ModelState.AddModelError(nameof(model.SectionId), "Selected section belongs to a different stream / group.");
                }
            }

            if (!ModelState.IsValid)
            {
                await PopulateFormLookupsAsync();
                return View(model);
            }

            var student = await _context.Students.FindAsync(model.Id);
            if (student == null) return NotFound();

            student.FirstName = model.FirstName.Trim();
            student.LastName = model.LastName.Trim();
            student.DateOfBirth = model.DateOfBirth;
            student.Gender = model.Gender.Trim();
            student.AcademicClassId = model.AcademicClassId;
            student.AcademicGroupId = (selectedClass != null && selectedClass.IsHigherSecondary) ? model.AcademicGroupId : null;
            student.SectionId = model.SectionId;
            student.EnrollmentDate = model.EnrollmentDate;
            student.IsActive = model.IsActive;

            if (model.ExistingParentId.HasValue && model.ExistingParentId.Value > 0)
            {
                var alreadyLinked = await _context.StudentParents
                    .AnyAsync(sp => sp.StudentId == student.Id && sp.ParentId == model.ExistingParentId.Value);
                if (!alreadyLinked)
                {
                    _context.StudentParents.Add(new StudentParent
                    {
                        StudentId = student.Id,
                        ParentId = model.ExistingParentId.Value,
                        Relationship = string.IsNullOrWhiteSpace(model.ParentRelationship) ? "Parent" : model.ParentRelationship.Trim(),
                        IsPrimaryGuardian = false
                    });
                }
            }

            await _context.SaveChangesAsync();

            if (!string.IsNullOrEmpty(student.UserId))
            {
                var user = await _userManager.FindByIdAsync(student.UserId);
                if (user != null)
                {
                    user.FullName = $"{student.FirstName} {student.LastName}";
                    user.IsActive = student.IsActive;
                    await _userManager.UpdateAsync(user);
                }
            }

            TempData["SuccessMessage"] = $"Updated student '{student.FirstName} {student.LastName}'.";
            return RedirectToAction(nameof(Details), new { id = student.Id });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            var student = await _context.Students.FindAsync(id);
            if (student == null) return NotFound();

            student.IsActive = !student.IsActive;
            await _context.SaveChangesAsync();

            if (!string.IsNullOrEmpty(student.UserId))
            {
                var user = await _userManager.FindByIdAsync(student.UserId);
                if (user != null)
                {
                    user.IsActive = student.IsActive;
                    await _userManager.UpdateAsync(user);
                }
            }

            TempData["SuccessMessage"] = $"Student '{student.FirstName} {student.LastName}' is now {(student.IsActive ? "Active" : "Inactive")}.";
            return RedirectToAction(nameof(Index));
        }

        private sealed record TeacherStudentScope(
            HashSet<int> ClassIds,
            HashSet<(int ClassId, int? SectionId)> Pairs);

        private async Task<TeacherStudentScope> GetTeacherStudentScopeAsync()
        {
            var userId = _userManager.GetUserId(User);
            var email = User.Identity?.Name;
            var teacher = await _context.Teachers.FirstOrDefaultAsync(t => t.UserId == userId || t.Email == email);
            if (teacher == null)
                return new TeacherStudentScope(new HashSet<int>(), new HashSet<(int, int?)>());

            var pairs = new HashSet<(int ClassId, int? SectionId)>();

            // 1. Class Teacher assignments
            var ctSections = await _context.Sections
                .Where(s => s.ClassTeacherId == teacher.Id && s.IsActive)
                .Select(s => new { s.AcademicClassId, s.Id })
                .ToListAsync();
            foreach (var s in ctSections)
                pairs.Add((s.AcademicClassId, s.Id));

            // 2. Subject Teacher assignments
            var taList = await _context.TeacherAssignments
                .Where(ta => ta.TeacherId == teacher.Id)
                .Select(ta => new { ta.AcademicClassId, ta.SectionId })
                .ToListAsync();
            foreach (var ta in taList)
                pairs.Add((ta.AcademicClassId, ta.SectionId));

            // 3. Timetable periods
            var ttList = await _context.Timetables
                .Where(t => t.TeacherId == teacher.Id)
                .Select(t => new { t.AcademicClassId, t.SectionId })
                .ToListAsync();
            foreach (var t in ttList)
                pairs.Add((t.AcademicClassId, t.SectionId));

            var classIds = pairs.Select(p => p.ClassId).ToHashSet();
            return new TeacherStudentScope(classIds, pairs);
        }

        private static bool IsStudentInScope(Student student, TeacherStudentScope scope)
        {
            return scope.Pairs.Contains((student.AcademicClassId, null))
                || scope.Pairs.Contains((student.AcademicClassId, student.SectionId));
        }

        private async Task PopulateFormLookupsAsync()
        {
            var classesQuery = _context.AcademicClasses.Include(c => c.AcademicYear).Where(c => c.IsActive).AsQueryable();
            var sectionsQuery = _context.Sections
                .Include(s => s.AcademicClass)
                .Include(s => s.AcademicGroup)
                .Where(s => s.IsActive)
                .AsQueryable();
            var groupsQuery = _context.AcademicGroups
                .Include(g => g.AcademicClass)
                .Where(g => g.IsActive)
                .AsQueryable();

            if (!User.IsInRole("Admin"))
            {
                var scope = await GetTeacherStudentScopeAsync();
                classesQuery = classesQuery.Where(c => scope.ClassIds.Contains(c.Id));
                sectionsQuery = sectionsQuery.Where(s => scope.ClassIds.Contains(s.AcademicClassId));
                groupsQuery = groupsQuery.Where(g => scope.ClassIds.Contains(g.AcademicClassId));
            }

            ViewBag.Classes = await classesQuery
                .OrderBy(c => c.DisplayOrder == 0 ? int.MaxValue : c.DisplayOrder)
                .ThenBy(c => c.Name)
                .ToListAsync();
            ViewBag.Groups = await groupsQuery
                .OrderBy(g => g.AcademicClass!.DisplayOrder)
                .ThenBy(g => g.Name)
                .ToListAsync();
            ViewBag.Sections = await sectionsQuery
                .OrderBy(s => s.AcademicClass!.DisplayOrder)
                .ThenBy(s => s.AcademicGroup != null ? s.AcademicGroup.Name : "")
                .ThenBy(s => s.Name)
                .ToListAsync();
            ViewBag.Parents = await _context.Parents.OrderBy(p => p.FullName).ToListAsync();
        }

        private async Task<string> GenerateNextStudentNumberAsync()
        {
            var year = DateTime.UtcNow.Year;
            var prefix = $"STU-{year}-";
            var existing = await _context.Students
                .Where(s => s.AdmissionNumber.StartsWith(prefix))
                .Select(s => s.AdmissionNumber)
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
