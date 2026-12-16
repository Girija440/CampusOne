using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using CampusOne.Services;
using CampusOne.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Controllers
{
    [Authorize]
    public class AssignmentController : Controller
    {
        private readonly IAssignmentService _assignmentService;
        private readonly INotificationService _notificationService;
        private readonly IPortalUserResolver _portalResolver;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _environment;

        private const long MaxAttachmentBytes = 10 * 1024 * 1024;
        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf", ".doc", ".docx", ".txt", ".jpg", ".jpeg", ".png", ".zip"
        };

        public AssignmentController(
            IAssignmentService assignmentService,
            INotificationService notificationService,
            IPortalUserResolver portalResolver,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IWebHostEnvironment environment)
        {
            _assignmentService = assignmentService;
            _notificationService = notificationService;
            _portalResolver = portalResolver;
            _context = context;
            _userManager = userManager;
            _environment = environment;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            int? academicYearId = null,
            int? classId = null,
            int? sectionId = null,
            int? subjectId = null,
            string? status = null,
            int? studentId = null)
        {
            var all = (await _assignmentService.GetAllAssignmentsAsync()).ToList();
            var activeStudents = await _context.Students
                .Include(s => s.AcademicClass)
                .Include(s => s.Section)
                .Where(s => s.IsActive)
                .ToListAsync();

            var vm = new AssignmentIndexViewModel
            {
                SelectedAcademicYearId = academicYearId,
                SelectedClassId = classId,
                SelectedSectionId = sectionId,
                SelectedSubjectId = subjectId,
                SelectedStatus = status,
                SelectedStudentId = studentId
            };

            if (User.IsInRole("Admin"))
            {
                await PopulateIndexFiltersAsync(null);
                var scoped = FilterAssignments(all, academicYearId, classId, sectionId, subjectId);

                foreach (var a in scoped)
                {
                    var item = BuildAdminTeacherItem(a, activeStudents);
                    if (!MatchesStatusFilter(item.DisplayStatus, status)) continue;
                    vm.Items.Add(item);
                }
            }
            else if (User.IsInRole("Teacher"))
            {
                var teacher = await ResolveCurrentTeacherAsync();
                ViewBag.CurrentTeacher = teacher;
                await PopulateIndexFiltersAsync(teacher?.Id);

                var scoped = teacher == null
                    ? Enumerable.Empty<Assignment>()
                    : FilterAssignments(all.Where(a => a.TeacherId == teacher.Id), academicYearId, classId, sectionId, subjectId);

                foreach (var a in scoped)
                {
                    var item = BuildAdminTeacherItem(a, activeStudents);
                    if (!MatchesStatusFilter(item.DisplayStatus, status)) continue;
                    vm.Items.Add(item);
                }
            }
            else if (User.IsInRole("Student"))
            {
                var student = await ResolveCurrentStudentAsync();
                ViewBag.CurrentStudent = student;
                await PopulateIndexFiltersAsync(null, student?.AcademicClassId);

                var scoped = student == null
                    ? Enumerable.Empty<Assignment>()
                    : FilterAssignments(
                        all.Where(a => a.IsActive && IsStudentEligible(student, a)),
                        academicYearId, null, null, subjectId);

                foreach (var a in scoped)
                {
                    var sub = a.Submissions.FirstOrDefault(s => s.StudentId == student!.Id);
                    var item = BuildStudentItem(a, student!, sub);
                    if (!MatchesStatusFilter(item.DisplayStatus, status)) continue;
                    vm.Items.Add(item);
                }
            }
            else
            {
                var children = await ResolveParentChildrenAsync();
                ViewBag.ParentChildren = children;
                var targetChildren = (studentId.HasValue && children.Any(c => c.Id == studentId.Value))
                    ? children.Where(c => c.Id == studentId.Value).ToList()
                    : children;

                await PopulateIndexFiltersAsync(null);

                var scoped = FilterAssignments(
                    all.Where(a => a.IsActive && targetChildren.Any(c => IsStudentEligible(c, a))),
                    academicYearId, null, null, subjectId);

                foreach (var a in scoped)
                {
                    foreach (var child in targetChildren.Where(c => IsStudentEligible(c, a)))
                    {
                        var sub = a.Submissions.FirstOrDefault(s => s.StudentId == child.Id);
                        var item = BuildStudentItem(a, child, sub, includeStudentName: true);
                        if (!MatchesStatusFilter(item.DisplayStatus, status)) continue;
                        vm.Items.Add(item);
                    }
                }
            }

            if (User.IsInRole("Admin") || User.IsInRole("Teacher"))
            {
                vm.PendingCount = vm.Items.Count(i => i.DisplayStatus == "Pending");
                vm.SubmittedCount = vm.Items.Sum(i => i.SubmittedCount);
                vm.OverdueCount = vm.Items.Count(i => i.IsOverdue);
                vm.EvaluatedCount = vm.Items.Sum(i => i.EvaluatedCount);
            }
            else
            {
                vm.PendingCount = vm.Items.Count(i => i.DisplayStatus == "Pending");
                vm.SubmittedCount = vm.Items.Count(i => i.DisplayStatus == "Submitted");
                vm.OverdueCount = vm.Items.Count(i => i.DisplayStatus == "Overdue");
                vm.EvaluatedCount = vm.Items.Count(i => i.DisplayStatus == "Evaluated");
            }

            return View(vm);
        }

        [Authorize(Roles = "Admin,Teacher")]
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            var currentTeacher = User.IsInRole("Teacher") ? await ResolveCurrentTeacherAsync() : null;
            if (User.IsInRole("Teacher") && currentTeacher == null)
            {
                TempData["ErrorMessage"] = "No active Teacher profile is linked to your account.";
                return RedirectToAction(nameof(Index));
            }

            var defaultYearId = await _context.AcademicYears
                .OrderByDescending(y => y.IsCurrent)
                .ThenByDescending(y => y.StartDate)
                .Select(y => y.Id)
                .FirstOrDefaultAsync();

            await PopulateFormLookupsAsync(currentTeacher?.Id);
            return View(new AssignmentFormViewModel
            {
                AcademicYearId = defaultYearId,
                TeacherId = currentTeacher?.Id ?? 0,
                AssignedDate = DateTime.Today,
                DueDate = DateTime.Today.AddDays(7),
                MaxMarks = 100m,
                AllowSubmissions = true,
                IsActive = true
            });
        }

        [Authorize(Roles = "Admin,Teacher")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(12 * 1024 * 1024)]
        public async Task<IActionResult> Create(AssignmentFormViewModel model)
        {
            var currentTeacher = User.IsInRole("Teacher") ? await ResolveCurrentTeacherAsync() : null;
            if (User.IsInRole("Teacher"))
            {
                if (currentTeacher == null) return Forbid();
                model.TeacherId = currentTeacher.Id;
            }

            await ValidateAssignmentFormAsync(model, currentTeacher);
            if (!ModelState.IsValid)
            {
                await PopulateFormLookupsAsync(currentTeacher?.Id);
                return View(model);
            }

            string? storedPath = null;
            string? originalName = null;
            if (model.Attachment != null && model.Attachment.Length > 0)
            {
                (storedPath, originalName) = await SavePrivateFileAsync(model.Attachment, "AssignmentResources");
            }

            var assignment = new Assignment
            {
                AcademicYearId = model.AcademicYearId,
                AcademicClassId = model.AcademicClassId,
                AcademicGroupId = model.AcademicGroupId > 0 ? model.AcademicGroupId : null,
                SectionId = model.SectionId > 0 ? model.SectionId : null,
                SubjectId = model.SubjectId,
                TeacherId = model.TeacherId,
                Title = model.Title.Trim(),
                Instructions = model.Instructions.Trim(),
                AssignedDate = model.AssignedDate.Date,
                DueDate = model.DueDate.Date,
                MaxMarks = Math.Round(model.MaxMarks, 2),
                AttachmentStoredPath = storedPath,
                AttachmentFileName = originalName,
                AllowSubmissions = model.AllowSubmissions,
                IsActive = model.IsActive,
                CreatedByUserId = _userManager.GetUserId(User)
            };

            try
            {
                await _assignmentService.CreateAssignmentAsync(assignment);
            }
            catch
            {
                DeletePrivateFileIfUnused(storedPath);
                throw;
            }

            if (assignment.IsActive)
            {
                await NotifyAssignmentPublishedAsync(assignment);
            }

            TempData["SuccessMessage"] = $"Assignment '{assignment.Title}' created successfully.";
            return RedirectToAction(nameof(Details), new { id = assignment.Id });
        }

        [Authorize(Roles = "Admin,Teacher")]
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var assignment = await _assignmentService.GetAssignmentByIdAsync(id);
            if (assignment == null) return NotFound();

            var currentTeacher = User.IsInRole("Teacher") ? await ResolveCurrentTeacherAsync() : null;
            if (User.IsInRole("Teacher") && (currentTeacher == null || assignment.TeacherId != currentTeacher.Id))
            {
                return Forbid();
            }

            await PopulateFormLookupsAsync(currentTeacher?.Id);
            return View(new AssignmentFormViewModel
            {
                Id = assignment.Id,
                AcademicYearId = assignment.AcademicYearId,
                AcademicClassId = assignment.AcademicClassId,
                AcademicGroupId = assignment.AcademicGroupId,
                SectionId = assignment.SectionId,
                SubjectId = assignment.SubjectId,
                TeacherId = assignment.TeacherId,
                Title = assignment.Title,
                Instructions = assignment.Instructions,
                AssignedDate = assignment.AssignedDate,
                DueDate = assignment.DueDate,
                MaxMarks = assignment.MaxMarks,
                AllowSubmissions = assignment.AllowSubmissions,
                IsActive = assignment.IsActive,
                ExistingAttachmentName = assignment.AttachmentFileName
            });
        }

        [Authorize(Roles = "Admin,Teacher")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(12 * 1024 * 1024)]
        public async Task<IActionResult> Edit(AssignmentFormViewModel model)
        {
            var existing = await _assignmentService.GetAssignmentByIdAsync(model.Id);
            if (existing == null) return NotFound();

            var currentTeacher = User.IsInRole("Teacher") ? await ResolveCurrentTeacherAsync() : null;
            if (User.IsInRole("Teacher"))
            {
                if (currentTeacher == null || existing.TeacherId != currentTeacher.Id)
                {
                    return Forbid();
                }
                model.TeacherId = currentTeacher.Id;
            }

            await ValidateAssignmentFormAsync(model, currentTeacher);
            if (!ModelState.IsValid)
            {
                model.ExistingAttachmentName = existing.AttachmentFileName;
                await PopulateFormLookupsAsync(currentTeacher?.Id);
                return View(model);
            }

            var oldStoredPath = existing.AttachmentStoredPath;
            string? newPath = null;
            string? newName = null;
            if (model.Attachment != null && model.Attachment.Length > 0)
            {
                (newPath, newName) = await SavePrivateFileAsync(model.Attachment, "AssignmentResources");
            }

            try
            {
                await _assignmentService.UpdateAssignmentAsync(new Assignment
                {
                    Id = model.Id,
                    AcademicYearId = model.AcademicYearId,
                    AcademicClassId = model.AcademicClassId,
                    AcademicGroupId = model.AcademicGroupId > 0 ? model.AcademicGroupId : null,
                    SectionId = model.SectionId > 0 ? model.SectionId : null,
                    SubjectId = model.SubjectId,
                    TeacherId = model.TeacherId,
                    Title = model.Title.Trim(),
                    Instructions = model.Instructions.Trim(),
                    AssignedDate = model.AssignedDate.Date,
                    DueDate = model.DueDate.Date,
                    MaxMarks = Math.Round(model.MaxMarks, 2),
                    AttachmentStoredPath = newPath,
                    AttachmentFileName = newName,
                    AllowSubmissions = model.AllowSubmissions,
                    IsActive = model.IsActive
                });

                if (!string.IsNullOrWhiteSpace(newPath) &&
                    !string.IsNullOrWhiteSpace(oldStoredPath) &&
                    !string.Equals(newPath, oldStoredPath, StringComparison.OrdinalIgnoreCase))
                {
                    var stillReferenced = await _context.Assignments
                        .AnyAsync(a => a.Id != model.Id && a.AttachmentStoredPath == oldStoredPath);
                    if (!stillReferenced)
                    {
                        DeletePrivateFileIfUnused(oldStoredPath);
                    }
                }
            }
            catch
            {
                DeletePrivateFileIfUnused(newPath);
                throw;
            }

            TempData["SuccessMessage"] = "Assignment updated successfully.";
            return RedirectToAction(nameof(Details), new { id = model.Id });
        }

        [Authorize(Roles = "Admin,Teacher")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleActive(int id)
        {
            var existing = await _assignmentService.GetAssignmentByIdAsync(id);
            if (existing == null) return NotFound();

            if (User.IsInRole("Teacher"))
            {
                var teacher = await ResolveCurrentTeacherAsync();
                if (teacher == null || existing.TeacherId != teacher.Id) return Forbid();
            }

            await _assignmentService.SetAssignmentActiveAsync(id, !existing.IsActive);
            TempData["SuccessMessage"] = existing.IsActive
                ? $"Assignment '{existing.Title}' deactivated."
                : $"Assignment '{existing.Title}' reactivated.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var assignment = await _assignmentService.GetAssignmentByIdAsync(id);
            if (assignment == null) return NotFound();

            var eligibleStudents = await _context.Students
                .Where(s => s.IsActive &&
                            s.AcademicClassId == assignment.AcademicClassId &&
                            (!assignment.SectionId.HasValue || s.SectionId == assignment.SectionId) &&
                            (!assignment.AcademicGroupId.HasValue || s.AcademicGroupId == assignment.AcademicGroupId))
                .ToListAsync();

            var vm = new AssignmentDetailsViewModel
            {
                Assignment = assignment,
                IsOverdue = DateTime.Today > assignment.DueDate.Date,
                TotalEligibleStudents = eligibleStudents.Count,
                SubmissionInput = new AssignmentSubmissionInputViewModel { AssignmentId = assignment.Id }
            };

            if (User.IsInRole("Admin"))
            {
                vm.CanManage = true;
                vm.AllSubmissions = assignment.Submissions.OrderByDescending(s => s.SubmittedAt).ToList();
            }
            else if (User.IsInRole("Teacher"))
            {
                var teacher = await ResolveCurrentTeacherAsync();
                if (teacher == null || assignment.TeacherId != teacher.Id) return Forbid();
                vm.CanManage = true;
                vm.AllSubmissions = assignment.Submissions.OrderByDescending(s => s.SubmittedAt).ToList();
            }
            else if (User.IsInRole("Student"))
            {
                var student = await ResolveCurrentStudentAsync();
                if (student == null || !assignment.IsActive || !IsStudentEligible(student, assignment))
                {
                    return Forbid();
                }

                vm.MySubmission = assignment.Submissions.FirstOrDefault(s => s.StudentId == student.Id);
                vm.CanSubmit = vm.MySubmission == null && assignment.AllowSubmissions && !vm.IsOverdue;
            }
            else
            {
                var children = await ResolveParentChildrenAsync();
                var matchingChildren = children.Where(c => IsStudentEligible(c, assignment)).ToList();
                if (!assignment.IsActive || !matchingChildren.Any())
                {
                    return Forbid();
                }

                foreach (var child in matchingChildren)
                {
                    var sub = assignment.Submissions.FirstOrDefault(s => s.StudentId == child.Id);
                    vm.ChildSubmissions.Add((child, sub));
                }
            }

            return View(vm);
        }

        [Authorize(Roles = "Student")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(12 * 1024 * 1024)]
        public async Task<IActionResult> Submit(AssignmentSubmissionInputViewModel model)
        {
            var assignment = await _assignmentService.GetAssignmentByIdAsync(model.AssignmentId);
            if (assignment == null) return NotFound();

            var student = await ResolveCurrentStudentAsync();
            if (student == null || !assignment.IsActive || !IsStudentEligible(student, assignment))
            {
                return Forbid();
            }

            if (!ModelState.IsValid)
            {
                var firstError = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m));
                TempData["ErrorMessage"] = firstError ?? "Submission details are invalid.";
                return RedirectToAction(nameof(Details), new { id = assignment.Id });
            }

            var hasNotes = !string.IsNullOrWhiteSpace(model.SubmissionNotes);
            var hasFile = model.SubmissionFile != null && model.SubmissionFile.Length > 0;
            if (!hasNotes && !hasFile)
            {
                TempData["ErrorMessage"] = "Please enter written notes or attach a submission file.";
                return RedirectToAction(nameof(Details), new { id = assignment.Id });
            }

            if (hasFile)
            {
                var ext = Path.GetExtension(model.SubmissionFile!.FileName);
                if (string.IsNullOrEmpty(ext) ||
                    !AllowedExtensions.Contains(ext) ||
                    model.SubmissionFile.Length > MaxAttachmentBytes ||
                    !FileValidationHelper.HasValidFileSignature(model.SubmissionFile, ext))
                {
                    TempData["ErrorMessage"] = "Submission file must be a valid PDF, DOC, DOCX, TXT, JPG, PNG, or ZIP file up to 10 MB.";
                    return RedirectToAction(nameof(Details), new { id = assignment.Id });
                }
            }

            string? storedPath = null;
            string? originalName = null;
            if (hasFile)
            {
                (storedPath, originalName) = await SavePrivateFileAsync(
                    model.SubmissionFile!,
                    Path.Combine("AssignmentSubmissions", assignment.Id.ToString()));
            }

            var (ok, err) = await _assignmentService.CreateSubmissionAsync(new AssignmentSubmission
            {
                AssignmentId = assignment.Id,
                StudentId = student.Id,
                SubmissionNotes = hasNotes ? model.SubmissionNotes!.Trim() : null,
                FileStoredPath = storedPath,
                FileOriginalName = originalName
            });

            if (!ok)
            {
                if (!string.IsNullOrEmpty(storedPath) && System.IO.File.Exists(storedPath))
                {
                    System.IO.File.Delete(storedPath);
                }
                TempData["ErrorMessage"] = err ?? "Unable to submit assignment.";
                return RedirectToAction(nameof(Details), new { id = assignment.Id });
            }

            if (!string.IsNullOrEmpty(assignment.Teacher?.UserId))
            {
                await _notificationService.CreateNotificationAsync(new Notification
                {
                    UserId = assignment.Teacher.UserId,
                    Title = $"Homework Submitted: {assignment.Title}",
                    Message = $"{student.FirstName} {student.LastName} submitted '{assignment.Title}' ({assignment.Subject?.Name ?? "Subject"}).",
                    NotificationType = "Assignment",
                    LinkUrl = $"/Assignment/Details/{assignment.Id}",
                    CreatedByUserId = _userManager.GetUserId(User)
                });
            }

            TempData["SuccessMessage"] = "Your assignment has been submitted successfully.";
            return RedirectToAction(nameof(Details), new { id = assignment.Id });
        }

        [Authorize(Roles = "Admin,Teacher")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Evaluate(int submissionId, decimal marksObtained, string? teacherFeedback)
        {
            var submission = await _assignmentService.GetSubmissionByIdAsync(submissionId);
            if (submission == null || submission.Assignment == null) return NotFound();

            if (User.IsInRole("Teacher"))
            {
                var teacher = await ResolveCurrentTeacherAsync();
                if (teacher == null || submission.Assignment.TeacherId != teacher.Id) return Forbid();
            }

            var evaluatorId = _userManager.GetUserId(User) ?? string.Empty;
            var (ok, err) = await _assignmentService.EvaluateSubmissionAsync(submissionId, marksObtained, teacherFeedback, evaluatorId);
            if (!ok)
            {
                TempData["ErrorMessage"] = err ?? "Unable to save evaluation.";
                return RedirectToAction(nameof(Details), new { id = submission.AssignmentId });
            }

            var recipientIds = new HashSet<string>();
            if (!string.IsNullOrWhiteSpace(submission.Student?.UserId))
                recipientIds.Add(submission.Student.UserId);
            if (submission.Student?.StudentParents != null)
            {
                foreach (var sp in submission.Student.StudentParents)
                {
                    if (!string.IsNullOrWhiteSpace(sp.Parent?.UserId))
                        recipientIds.Add(sp.Parent.UserId);
                }
            }

            foreach (var uid in recipientIds)
            {
                await _notificationService.CreateNotificationAsync(new Notification
                {
                    UserId = uid,
                    Title = $"Assignment Evaluated: {submission.Assignment.Title}",
                    Message = $"{submission.Student?.FirstName} {submission.Student?.LastName} scored {marksObtained:0.##}/{submission.Assignment.MaxMarks:0.##} in '{submission.Assignment.Title}'.",
                    NotificationType = "Assignment",
                    LinkUrl = $"/Assignment/Details/{submission.AssignmentId}",
                    CreatedByUserId = evaluatorId
                });
            }

            TempData["SuccessMessage"] = $"Evaluation saved for {submission.Student?.FirstName} {submission.Student?.LastName}.";
            return RedirectToAction(nameof(Details), new { id = submission.AssignmentId });
        }

        [HttpGet]
        public async Task<IActionResult> DownloadAttachment(int id)
        {
            var assignment = await _assignmentService.GetAssignmentByIdAsync(id);
            if (assignment == null || string.IsNullOrWhiteSpace(assignment.AttachmentStoredPath)) return NotFound();

            if (!await CanAccessAssignmentAsync(assignment)) return Forbid();

            var allowedRoot = Path.Combine(_environment.ContentRootPath, "App_Data", "AssignmentResources");
            var fullPath = Path.GetFullPath(assignment.AttachmentStoredPath);
            if (!FileValidationHelper.IsPathWithinRoot(fullPath, allowedRoot) || !System.IO.File.Exists(fullPath))
            {
                return NotFound();
            }

            return PhysicalFile(fullPath, "application/octet-stream", Path.GetFileName(assignment.AttachmentFileName) ?? "attachment");
        }

        [HttpGet]
        public async Task<IActionResult> DownloadSubmissionFile(int submissionId)
        {
            var submission = await _assignmentService.GetSubmissionByIdAsync(submissionId);
            if (submission == null || submission.Assignment == null || string.IsNullOrWhiteSpace(submission.FileStoredPath))
                return NotFound();

            var authorized = false;
            if (User.IsInRole("Admin"))
            {
                authorized = true;
            }
            else if (User.IsInRole("Teacher"))
            {
                var teacher = await ResolveCurrentTeacherAsync();
                authorized = teacher != null && submission.Assignment.TeacherId == teacher.Id;
            }
            else if (User.IsInRole("Student"))
            {
                var student = await ResolveCurrentStudentAsync();
                authorized = student != null && submission.StudentId == student.Id;
            }
            else
            {
                var children = await ResolveParentChildrenAsync();
                authorized = children.Any(c => c.Id == submission.StudentId);
            }

            if (!authorized) return Forbid();

            var allowedRoot = Path.Combine(_environment.ContentRootPath, "App_Data", "AssignmentSubmissions");
            var fullPath = Path.GetFullPath(submission.FileStoredPath);
            if (!FileValidationHelper.IsPathWithinRoot(fullPath, allowedRoot) || !System.IO.File.Exists(fullPath))
            {
                return NotFound();
            }

            return PhysicalFile(fullPath, "application/octet-stream", Path.GetFileName(submission.FileOriginalName) ?? "submission");
        }

        private async Task<bool> CanAccessAssignmentAsync(Assignment assignment)
        {
            if (User.IsInRole("Admin")) return true;

            if (User.IsInRole("Teacher"))
            {
                var teacher = await ResolveCurrentTeacherAsync();
                return teacher != null && assignment.TeacherId == teacher.Id;
            }

            if (User.IsInRole("Student"))
            {
                var student = await ResolveCurrentStudentAsync();
                return student != null && assignment.IsActive && IsStudentEligible(student, assignment);
            }

            var children = await ResolveParentChildrenAsync();
            return assignment.IsActive && children.Any(c => IsStudentEligible(c, assignment));
        }

        private async Task ValidateAssignmentFormAsync(AssignmentFormViewModel model, Teacher? currentTeacher)
        {
            if (model.DueDate.Date < model.AssignedDate.Date)
            {
                ModelState.AddModelError(nameof(model.DueDate), "Due date cannot be earlier than the assigned date.");
            }

            var academicClass = await _context.AcademicClasses.FirstOrDefaultAsync(c => c.Id == model.AcademicClassId && c.IsActive);
            if (academicClass == null)
            {
                ModelState.AddModelError(nameof(model.AcademicClassId), "Please select a valid standard.");
            }
            else if (academicClass.AcademicYearId != model.AcademicYearId)
            {
                ModelState.AddModelError(nameof(model.AcademicClassId), "Selected standard does not belong to the chosen academic year.");
            }

            if (model.SectionId.HasValue && model.SectionId.Value > 0)
            {
                var sec = await _context.Sections.FirstOrDefaultAsync(s => s.Id == model.SectionId.Value && s.IsActive);
                if (sec == null || sec.AcademicClassId != model.AcademicClassId)
                {
                    ModelState.AddModelError(nameof(model.SectionId), "Selected section does not belong to the chosen standard.");
                }
                else if (sec.AcademicGroupId.HasValue)
                {
                    model.AcademicGroupId = sec.AcademicGroupId;
                }
            }

            var subject = await _context.Subjects.FirstOrDefaultAsync(s => s.Id == model.SubjectId && s.IsActive);
            if (subject == null || subject.AcademicClassId != model.AcademicClassId)
            {
                ModelState.AddModelError(nameof(model.SubjectId), "Selected subject does not belong to the chosen standard.");
            }
            else if (model.AcademicGroupId.HasValue && model.AcademicGroupId.Value > 0)
            {
                var inGroup = await _context.AcademicGroupSubjects.AnyAsync(gs =>
                    gs.AcademicGroupId == model.AcademicGroupId.Value && gs.SubjectId == model.SubjectId);
                if (!inGroup)
                {
                    ModelState.AddModelError(nameof(model.SubjectId), "Selected subject does not belong to the chosen stream.");
                }
            }

            var teacherExists = await _context.Teachers.AnyAsync(t => t.Id == model.TeacherId && t.IsActive);
            if (!teacherExists)
            {
                ModelState.AddModelError(nameof(model.TeacherId), "Please select an active teacher.");
            }
            else if (currentTeacher != null)
            {
                var teachesSubject = await _context.TeacherAssignments.AnyAsync(ta =>
                    ta.TeacherId == currentTeacher.Id &&
                    ta.AcademicClassId == model.AcademicClassId &&
                    ta.SubjectId == model.SubjectId &&
                    (!model.SectionId.HasValue || !ta.SectionId.HasValue || ta.SectionId == model.SectionId));

                var scheduledSubject = await _context.Timetables.AnyAsync(t =>
                    t.TeacherId == currentTeacher.Id &&
                    t.AcademicClassId == model.AcademicClassId &&
                    t.SubjectId == model.SubjectId &&
                    (!model.SectionId.HasValue || t.SectionId == model.SectionId));

                var isClassTeacher = model.SectionId.HasValue && await _context.Sections.AnyAsync(s =>
                    s.Id == model.SectionId.Value && s.ClassTeacherId == currentTeacher.Id);

                if (!teachesSubject && !scheduledSubject && !isClassTeacher)
                {
                    ModelState.AddModelError(nameof(model.SubjectId), "You are only authorized to create assignments for standards and subjects assigned to you.");
                }
            }

            if (model.Attachment != null && model.Attachment.Length > 0)
            {
                var ext = Path.GetExtension(model.Attachment.FileName);
                if (string.IsNullOrEmpty(ext) ||
                    !AllowedExtensions.Contains(ext) ||
                    model.Attachment.Length > MaxAttachmentBytes ||
                    !FileValidationHelper.HasValidFileSignature(model.Attachment, ext))
                {
                    ModelState.AddModelError(nameof(model.Attachment), "Attachment must be a valid PDF, DOC, DOCX, TXT, JPG, PNG, or ZIP file up to 10 MB.");
                }
            }
        }

        private void DeletePrivateFileIfUnused(string? storedPath)
        {
            if (string.IsNullOrWhiteSpace(storedPath))
            {
                return;
            }

            var allowedRoot = Path.Combine(_environment.ContentRootPath, "App_Data", "AssignmentResources");
            var fullPath = Path.GetFullPath(storedPath);
            if (FileValidationHelper.IsPathWithinRoot(fullPath, allowedRoot) && System.IO.File.Exists(fullPath))
            {
                System.IO.File.Delete(fullPath);
            }
        }

        private async Task NotifyAssignmentPublishedAsync(Assignment assignment)
        {
            var students = await _context.Students
                .Include(s => s.StudentParents)
                    .ThenInclude(sp => sp.Parent)
                .Where(s => s.IsActive &&
                            s.AcademicClassId == assignment.AcademicClassId &&
                            (!assignment.SectionId.HasValue || s.SectionId == assignment.SectionId) &&
                            (!assignment.AcademicGroupId.HasValue || s.AcademicGroupId == assignment.AcademicGroupId))
                .ToListAsync();

            var recipientIds = new HashSet<string>();
            foreach (var st in students)
            {
                if (!string.IsNullOrWhiteSpace(st.UserId)) recipientIds.Add(st.UserId);
                foreach (var sp in st.StudentParents)
                {
                    if (!string.IsNullOrWhiteSpace(sp.Parent?.UserId)) recipientIds.Add(sp.Parent.UserId);
                }
            }

            var subjectName = await _context.Subjects
                .Where(s => s.Id == assignment.SubjectId)
                .Select(s => s.Name)
                .FirstOrDefaultAsync() ?? "Subject";

            var actorId = _userManager.GetUserId(User);
            foreach (var uid in recipientIds)
            {
                await _notificationService.CreateNotificationAsync(new Notification
                {
                    UserId = uid,
                    Title = $"New Homework: {assignment.Title}",
                    Message = $"{subjectName} assignment due on {assignment.DueDate:dd MMM yyyy}.",
                    NotificationType = "Assignment",
                    LinkUrl = $"/Assignment/Details/{assignment.Id}",
                    CreatedByUserId = actorId
                });
            }
        }

        private async Task<(string StoredPath, string OriginalName)> SavePrivateFileAsync(IFormFile file, string subFolder)
        {
            var folder = Path.Combine(_environment.ContentRootPath, "App_Data", subFolder);
            Directory.CreateDirectory(folder);
            var ext = Path.GetExtension(file.FileName);
            var storedName = $"{Guid.NewGuid():N}{ext}";
            var fullPath = Path.Combine(folder, storedName);

            await using var stream = new FileStream(fullPath, FileMode.CreateNew);
            await file.CopyToAsync(stream);

            return (fullPath, Path.GetFileName(file.FileName));
        }

        private static bool IsStudentEligible(Student student, Assignment assignment)
        {
            return student.AcademicClassId == assignment.AcademicClassId &&
                   (!assignment.SectionId.HasValue || student.SectionId == assignment.SectionId) &&
                   (!assignment.AcademicGroupId.HasValue || student.AcademicGroupId == assignment.AcademicGroupId);
        }

        private static IEnumerable<Assignment> FilterAssignments(
            IEnumerable<Assignment> source,
            int? yearId,
            int? classId,
            int? sectionId,
            int? subjectId)
        {
            if (yearId.HasValue && yearId.Value > 0)
                source = source.Where(a => a.AcademicYearId == yearId.Value);
            if (classId.HasValue && classId.Value > 0)
                source = source.Where(a => a.AcademicClassId == classId.Value);
            if (sectionId.HasValue && sectionId.Value > 0)
                source = source.Where(a => !a.SectionId.HasValue || a.SectionId == sectionId.Value);
            if (subjectId.HasValue && subjectId.Value > 0)
                source = source.Where(a => a.SubjectId == subjectId.Value);
            return source;
        }

        private static bool MatchesStatusFilter(string displayStatus, string? filter)
        {
            if (string.IsNullOrWhiteSpace(filter)) return true;
            return string.Equals(displayStatus, filter.Trim(), StringComparison.OrdinalIgnoreCase);
        }

        private static AssignmentListItemViewModel BuildAdminTeacherItem(Assignment a, List<Student> activeStudents)
        {
            var eligibleCount = activeStudents.Count(s => IsStudentEligible(s, a));
            var submittedCount = a.Submissions.Count;
            var evaluatedCount = a.Submissions.Count(s => s.Status == "Evaluated");
            var isOverdue = a.IsActive && DateTime.Today > a.DueDate.Date && submittedCount < eligibleCount;

            var status = !a.IsActive
                ? "Inactive"
                : eligibleCount > 0 && evaluatedCount >= eligibleCount
                    ? "Evaluated"
                    : submittedCount > 0 && submittedCount >= eligibleCount
                        ? "Submitted"
                        : isOverdue
                            ? "Overdue"
                            : "Pending";

            return new AssignmentListItemViewModel
            {
                Id = a.Id,
                Title = a.Title,
                AcademicYearName = a.AcademicYear?.Name ?? "-",
                ClassName = a.AcademicClass?.Name ?? "-",
                GroupName = a.AcademicGroup?.Name,
                SectionName = a.Section != null ? $"{a.Section.Name} Section" : "All Sections",
                SubjectName = a.Subject?.Name ?? "-",
                TeacherName = a.Teacher?.FullName ?? "-",
                AssignedDate = a.AssignedDate,
                DueDate = a.DueDate,
                MaxMarks = a.MaxMarks,
                HasAttachment = !string.IsNullOrWhiteSpace(a.AttachmentStoredPath),
                AllowSubmissions = a.AllowSubmissions,
                IsActive = a.IsActive,
                IsOverdue = isOverdue,
                TotalEligibleStudents = eligibleCount,
                SubmittedCount = submittedCount,
                EvaluatedCount = evaluatedCount,
                DisplayStatus = status
            };
        }

        private static AssignmentListItemViewModel BuildStudentItem(
            Assignment a,
            Student student,
            AssignmentSubmission? submission,
            bool includeStudentName = false)
        {
            var isOverdue = submission == null && DateTime.Today > a.DueDate.Date;
            var status = submission == null
                ? (isOverdue ? "Overdue" : "Pending")
                : (submission.Status == "Evaluated" ? "Evaluated" : "Submitted");

            return new AssignmentListItemViewModel
            {
                Id = a.Id,
                Title = a.Title,
                AcademicYearName = a.AcademicYear?.Name ?? "-",
                ClassName = a.AcademicClass?.Name ?? "-",
                GroupName = a.AcademicGroup?.Name,
                SectionName = a.Section != null ? $"{a.Section.Name} Section" : "All Sections",
                SubjectName = a.Subject?.Name ?? "-",
                TeacherName = a.Teacher?.FullName ?? "-",
                AssignedDate = a.AssignedDate,
                DueDate = a.DueDate,
                MaxMarks = a.MaxMarks,
                HasAttachment = !string.IsNullOrWhiteSpace(a.AttachmentStoredPath),
                AllowSubmissions = a.AllowSubmissions,
                IsActive = a.IsActive,
                IsOverdue = isOverdue,
                DisplayStatus = status,
                StudentName = includeStudentName ? $"{student.FirstName} {student.LastName}" : null,
                MarksObtained = submission?.MarksObtained,
                TeacherFeedback = submission?.TeacherFeedback
            };
        }

        private Task<Teacher?> ResolveCurrentTeacherAsync()
            => _portalResolver.ResolveTeacherAsync(User, activeOnly: true);

        private Task<Student?> ResolveCurrentStudentAsync()
            => _portalResolver.ResolveStudentAsync(User, activeOnly: true, includeHierarchy: true);

        private Task<List<Student>> ResolveParentChildrenAsync()
            => _portalResolver.ResolveParentChildrenAsync(User, activeOnly: true);

        private async Task PopulateIndexFiltersAsync(int? teacherId, int? classScopeId = null)
        {
            ViewBag.AcademicYears = await _context.AcademicYears
                .OrderByDescending(y => y.IsCurrent)
                .ThenByDescending(y => y.StartDate)
                .ToListAsync();

            var classQuery = _context.AcademicClasses
                .Include(c => c.AcademicYear)
                .Where(c => c.IsActive);

            if (teacherId.HasValue)
            {
                var tClassIds = await _context.TeacherAssignments
                    .Where(ta => ta.TeacherId == teacherId.Value)
                    .Select(ta => ta.AcademicClassId)
                    .Union(_context.Timetables.Where(t => t.TeacherId == teacherId.Value).Select(t => t.AcademicClassId))
                    .Union(_context.Sections.Where(s => s.ClassTeacherId == teacherId.Value).Select(s => s.AcademicClassId))
                    .Distinct()
                    .ToListAsync();
                classQuery = classQuery.Where(c => tClassIds.Contains(c.Id));
            }
            else if (classScopeId.HasValue)
            {
                classQuery = classQuery.Where(c => c.Id == classScopeId.Value);
            }

            var classes = await classQuery
                .OrderBy(c => c.DisplayOrder == 0 ? int.MaxValue : c.DisplayOrder)
                .ThenBy(c => c.Name)
                .ToListAsync();

            var classIds = classes.Select(c => c.Id).ToList();
            ViewBag.Classes = classes;
            ViewBag.Sections = await _context.Sections
                .Include(s => s.AcademicClass)
                .Include(s => s.AcademicGroup)
                .Where(s => s.IsActive && classIds.Contains(s.AcademicClassId))
                .OrderBy(s => s.AcademicClass!.DisplayOrder)
                .ThenBy(s => s.Name)
                .ToListAsync();
            ViewBag.Subjects = await _context.Subjects
                .Include(s => s.AcademicClass)
                .Where(s => s.IsActive && classIds.Contains(s.AcademicClassId))
                .OrderBy(s => s.AcademicClass!.DisplayOrder)
                .ThenBy(s => s.Name)
                .ToListAsync();
        }

        private async Task PopulateFormLookupsAsync(int? teacherId)
        {
            await PopulateIndexFiltersAsync(teacherId);
            ViewBag.Groups = await _context.AcademicGroups
                .Include(g => g.AcademicClass)
                .Where(g => g.IsActive)
                .OrderBy(g => g.AcademicClass!.DisplayOrder)
                .ThenBy(g => g.Name)
                .ToListAsync();
            ViewBag.Subjects = await _context.Subjects
                .Include(s => s.AcademicClass)
                .Include(s => s.AcademicGroupSubjects)
                .Where(s => s.IsActive)
                .OrderBy(s => s.AcademicClass!.DisplayOrder)
                .ThenBy(s => s.Name)
                .ToListAsync();
            ViewBag.Teachers = await _context.Teachers
                .Where(t => t.IsActive)
                .OrderBy(t => t.FullName)
                .ToListAsync();
        }
    }
}

