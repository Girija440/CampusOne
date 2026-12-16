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
    public class ResultController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly INotificationService _notificationService;
        private readonly IPortalUserResolver _portalResolver;
        private readonly UserManager<ApplicationUser> _userManager;

        public ResultController(
            ApplicationDbContext context,
            INotificationService notificationService,
            IPortalUserResolver portalResolver,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _notificationService = notificationService;
            _portalResolver = portalResolver;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index(int? examId)
        {
            var marksQuery = _context.Marks
                .Include(m => m.Student)
                    .ThenInclude(s => s!.AcademicClass)
                .Include(m => m.ExamSubject)
                    .ThenInclude(es => es!.Exam)
                .Include(m => m.ExamSubject)
                    .ThenInclude(es => es!.Subject)
                .AsQueryable();

            if (examId.HasValue && examId.Value > 0)
            {
                marksQuery = marksQuery.Where(m => m.ExamSubject != null && m.ExamSubject.ExamId == examId.Value);
            }

            TeacherScope? teacherScope = null;
            List<int> accessibleChildClassIds = new();

            if (User.IsInRole("Admin"))
            {
                // Full visibility
            }
            else if (User.IsInRole("Teacher"))
            {
                teacherScope = await _portalResolver.ResolveCurrentTeacherScopeAsync(User);
                var subjectIds = teacherScope?.SubjectScopes.Select(s => s.SubjectId).Distinct().ToList() ?? new List<int>();
                var classIds = teacherScope?.SubjectScopes.Select(s => s.ClassId).Distinct().ToList() ?? new List<int>();

                marksQuery = marksQuery.Where(m =>
                    m.ExamSubject != null &&
                    m.ExamSubject.Exam != null &&
                    m.Student != null &&
                    subjectIds.Contains(m.ExamSubject.SubjectId) &&
                    classIds.Contains(m.ExamSubject.Exam.AcademicClassId));
            }
            else if (User.IsInRole("Student"))
            {
                var student = await _portalResolver.ResolveStudentAsync(User, activeOnly: true, includeHierarchy: false);
                if (student == null)
                {
                    ViewBag.Exams = Array.Empty<Exam>();
                    return View(new List<ResultViewModel>());
                }

                accessibleChildClassIds.Add(student.AcademicClassId);
                marksQuery = marksQuery.Where(m =>
                    m.StudentId == student.Id &&
                    m.ExamSubject != null &&
                    m.ExamSubject.Exam != null &&
                    m.ExamSubject.Exam.AreResultsPublished);
            }
            else
            {
                var children = await _portalResolver.ResolveParentChildrenAsync(User, activeOnly: true);
                var childIds = children.Select(c => c.Id).ToList();
                accessibleChildClassIds = children.Select(c => c.AcademicClassId).Distinct().ToList();

                marksQuery = marksQuery.Where(m =>
                    childIds.Contains(m.StudentId) &&
                    m.ExamSubject != null &&
                    m.ExamSubject.Exam != null &&
                    m.ExamSubject.Exam.AreResultsPublished);
            }

            var marks = await marksQuery
                .OrderByDescending(m => m.UpdatedAt)
                .ToListAsync();

            if (User.IsInRole("Teacher"))
            {
                marks = teacherScope == null
                    ? new List<Mark>()
                    : marks.Where(m =>
                        m.ExamSubject?.Exam != null &&
                        m.Student != null &&
                        teacherScope.CoversExamSubject(m.ExamSubject.Exam.AcademicClassId, m.Student.SectionId, m.ExamSubject.SubjectId))
                    .ToList();
            }

            var allExams = await _context.Exams
                .Include(e => e.AcademicClass)
                .OrderByDescending(e => e.StartDate)
                .ToListAsync();

            ViewBag.Exams = User.IsInRole("Admin")
                ? allExams
                : User.IsInRole("Teacher")
                    ? (teacherScope == null ? new List<Exam>() : allExams.Where(e => teacherScope.ClassIds.Contains(e.AcademicClassId)).ToList())
                    : allExams.Where(e => e.AreResultsPublished && accessibleChildClassIds.Contains(e.AcademicClassId)).ToList();
            ViewBag.SelectedExamId = examId;

            var model = marks.Select(m =>
            {
                var maxMarks = m.ExamSubject?.MaximumMarks ?? 100;
                var pct = maxMarks > 0 ? Math.Round((m.ObtainedMarks / maxMarks) * 100m, 2) : 0m;
                return new ResultViewModel
                {
                    Id = m.Id,
                    StudentId = m.StudentId,
                    StudentName = m.Student != null ? $"{m.Student.FirstName} {m.Student.LastName}" : "-",
                    AdmissionNumber = m.Student?.AdmissionNumber ?? "-",
                    ExamId = m.ExamSubject?.ExamId ?? 0,
                    ExamName = m.ExamSubject?.Exam?.ExamName ?? "-",
                    ExamSubjectId = m.ExamSubjectId,
                    SubjectName = m.ExamSubject?.Subject?.Name ?? "-",
                    MaximumMarks = maxMarks,
                    PassingMarks = m.ExamSubject?.PassingMarks ?? 0,
                    ObtainedMarks = m.ObtainedMarks,
                    Percentage = pct,
                    Grade = m.Grade ?? CalculateGrade(m.ObtainedMarks, maxMarks, m.ExamSubject?.PassingMarks ?? 0),
                    Remarks = $"{m.Status}{(string.IsNullOrWhiteSpace(m.Remarks) ? "" : $" - {m.Remarks}")}"
                };
            }).ToList();

            return View(model);
        }

        [Authorize(Roles = "Admin,Teacher")]
        [HttpGet]
        public async Task<IActionResult> EnterMarks(int? examId, int? examSubjectId)
        {
            var isAdmin = User.IsInRole("Admin");
            var exams = await _context.Exams
                .Include(e => e.AcademicClass)
                .Include(e => e.AcademicGroup)
                .Include(e => e.Section)
                .Include(e => e.ExamSubjects)
                    .ThenInclude(es => es.Subject)
                .OrderByDescending(e => e.StartDate)
                .ToListAsync();

            var allowedSubjectIds = new List<int>();
            TeacherScope? scope = null;
            if (!isAdmin)
            {
                scope = await _portalResolver.ResolveCurrentTeacherScopeAsync(User);
                if (scope != null)
                {
                    allowedSubjectIds = scope.SubjectScopes.Select(s => s.SubjectId).Distinct().ToList();
                    exams = exams
                        .Where(e => e.ExamSubjects.Any(es => scope.CoversExamSubject(e.AcademicClassId, e.SectionId, es.SubjectId)))
                        .ToList();
                }
                else
                {
                    exams = new List<Exam>();
                }
            }

            ViewBag.Exams = exams;
            ViewBag.SelectedExamId = examId;
            ViewBag.SelectedExamSubjectId = examSubjectId;

            ExamSubject? chosenExamSubject = null;
            if (examSubjectId.HasValue)
            {
                chosenExamSubject = await _context.ExamSubjects
                    .Include(es => es.Exam)
                        .ThenInclude(e => e!.AcademicClass)
                    .Include(es => es.Exam)
                        .ThenInclude(e => e!.AcademicGroup)
                    .Include(es => es.Subject)
                    .FirstOrDefaultAsync(es => es.Id == examSubjectId.Value);

                if (chosenExamSubject?.Exam != null && !isAdmin &&
                    (scope == null || !scope.CoversExamSubject(chosenExamSubject.Exam.AcademicClassId, chosenExamSubject.Exam.SectionId, chosenExamSubject.SubjectId)))
                {
                    return Forbid();
                }
            }

            ViewBag.AllowedSubjectIds = allowedSubjectIds;
            ViewBag.ChosenExamSubject = chosenExamSubject;

            var entries = new List<ResultViewModel>();
            if (chosenExamSubject?.Exam != null)
            {
                var exam = chosenExamSubject.Exam;
                var studentsQuery = _context.Students
                    .Include(s => s.AcademicGroup)
                    .Include(s => s.Section)
                    .Where(s => s.IsActive && s.AcademicClassId == exam.AcademicClassId);

                if (exam.AcademicGroupId.HasValue)
                {
                    studentsQuery = studentsQuery.Where(s => s.AcademicGroupId == exam.AcademicGroupId.Value);
                }
                else
                {
                    // On Higher Secondary standards, only include students whose Group contains this Subject (if group-mapped)
                    var mappedGroupIds = await _context.AcademicGroupSubjects
                        .Where(gs => gs.SubjectId == chosenExamSubject.SubjectId)
                        .Select(gs => gs.AcademicGroupId)
                        .ToListAsync();

                    if (mappedGroupIds.Count > 0)
                    {
                        studentsQuery = studentsQuery.Where(s => !s.AcademicGroupId.HasValue || mappedGroupIds.Contains(s.AcademicGroupId.Value));
                    }
                }

                if (exam.SectionId.HasValue)
                {
                    studentsQuery = studentsQuery.Where(s => s.SectionId == exam.SectionId.Value);
                }

                // Restrict non-admin teacher to their exact assigned sections for this class and subject
                if (!isAdmin && scope != null)
                {
                    var (allowAllSecs, allowedSecIds) = scope.GetSubjectSectionAccess(exam.AcademicClassId, chosenExamSubject.SubjectId);
                    if (!allowAllSecs)
                    {
                        studentsQuery = studentsQuery.Where(s => s.SectionId.HasValue && allowedSecIds.Contains(s.SectionId.Value));
                    }
                }

                var students = await studentsQuery
                    .OrderBy(s => s.Section!.Name)
                    .ThenBy(s => s.FirstName)
                    .ToListAsync();

                var existingMarks = await _context.Marks
                    .Where(m => m.ExamSubjectId == chosenExamSubject.Id)
                    .ToDictionaryAsync(m => m.StudentId);

                foreach (var s in students)
                {
                    existingMarks.TryGetValue(s.Id, out var mark);
                    entries.Add(new ResultViewModel
                    {
                        StudentId = s.Id,
                        StudentName = $"{s.FirstName} {s.LastName} ({s.Section?.Name ?? "-"})",
                        AdmissionNumber = s.AdmissionNumber,
                        ExamId = chosenExamSubject.ExamId,
                        ExamSubjectId = chosenExamSubject.Id,
                        SubjectName = chosenExamSubject.Subject?.Name,
                        MaximumMarks = chosenExamSubject.MaximumMarks,
                        PassingMarks = chosenExamSubject.PassingMarks,
                        ObtainedMarks = mark?.ObtainedMarks ?? 0,
                        Grade = mark?.Grade,
                        Remarks = mark?.Remarks
                    });
                }
            }

            return View(entries);
        }

        [Authorize(Roles = "Admin,Teacher")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveMarks(
            int examId,
            int examSubjectId,
            int[] studentIds,
            decimal[] obtainedMarks,
            string?[] remarks,
            string submitAction)
        {
            var examSubject = await _context.ExamSubjects
                .Include(es => es.Exam)
                .FirstOrDefaultAsync(es => es.Id == examSubjectId && es.ExamId == examId);

            if (examSubject?.Exam == null) return NotFound();

            var isAdmin = User.IsInRole("Admin");
            TeacherScope? scope = null;
            if (!isAdmin)
            {
                scope = await _portalResolver.ResolveCurrentTeacherScopeAsync(User);
                if (scope == null || !scope.CoversExamSubject(examSubject.Exam.AcademicClassId, examSubject.Exam.SectionId, examSubject.SubjectId))
                {
                    return Forbid();
                }
            }

            if (studentIds == null || obtainedMarks == null || studentIds.Length == 0 || studentIds.Length != obtainedMarks.Length)
            {
                TempData["ErrorMessage"] = "Invalid marks submission payload.";
                return RedirectToAction(nameof(EnterMarks), new { examId, examSubjectId });
            }

            if (studentIds.Distinct().Count() != studentIds.Length)
            {
                TempData["ErrorMessage"] = "Duplicate student entries are not allowed.";
                return RedirectToAction(nameof(EnterMarks), new { examId, examSubjectId });
            }

            for (int i = 0; i < obtainedMarks.Length; i++)
            {
                if (obtainedMarks[i] < 0 || obtainedMarks[i] > examSubject.MaximumMarks)
                {
                    TempData["ErrorMessage"] = $"Marks must be between 0 and {examSubject.MaximumMarks}.";
                    return RedirectToAction(nameof(EnterMarks), new { examId, examSubjectId });
                }
            }

            // Ensure every submitted student ID belongs to the exam class/group/section AND the teacher's allowed sections
            var exam = examSubject.Exam;
            var mappedGroupIds = await _context.AcademicGroupSubjects
                .Where(gs => gs.SubjectId == examSubject.SubjectId)
                .Select(gs => gs.AcademicGroupId)
                .ToListAsync();

            var studentQuery = _context.Students
                .Where(s => s.IsActive &&
                            s.AcademicClassId == exam.AcademicClassId &&
                            studentIds.Contains(s.Id) &&
                            (!exam.AcademicGroupId.HasValue || s.AcademicGroupId == exam.AcademicGroupId.Value) &&
                            (!exam.SectionId.HasValue || s.SectionId == exam.SectionId.Value) &&
                            (mappedGroupIds.Count == 0 || !s.AcademicGroupId.HasValue || mappedGroupIds.Contains(s.AcademicGroupId.Value)));

            if (!isAdmin && scope != null)
            {
                var (allowAllSecs, allowedSecIds) = scope.GetSubjectSectionAccess(exam.AcademicClassId, examSubject.SubjectId);
                if (!allowAllSecs)
                {
                    studentQuery = studentQuery.Where(s => s.SectionId.HasValue && allowedSecIds.Contains(s.SectionId.Value));
                }
            }

            var validStudentIds = await studentQuery
                .Select(s => s.Id)
                .ToHashSetAsync();

            if (validStudentIds.Count != studentIds.Length)
            {
                return Forbid();
            }

            var currentUserId = _userManager.GetUserId(User);
            var targetStatus = exam.AreResultsPublished
                ? "Published"
                : string.Equals(submitAction, "submit", StringComparison.OrdinalIgnoreCase)
                    ? "Submitted"
                    : "Draft";

            await using var transaction = await _context.Database.BeginTransactionAsync();
            for (int i = 0; i < studentIds.Length; i++)
            {
                var studentId = studentIds[i];
                if (!validStudentIds.Contains(studentId)) continue;
                var score = obtainedMarks[i];
                var note = remarks != null && i < remarks.Length ? remarks[i]?.Trim() : null;
                var grade = CalculateGrade(score, examSubject.MaximumMarks, examSubject.PassingMarks);

                var existing = await _context.Marks
                    .FirstOrDefaultAsync(m => m.StudentId == studentId && m.ExamSubjectId == examSubjectId);

                if (existing == null)
                {
                    _context.Marks.Add(new Mark
                    {
                        StudentId = studentId,
                        ExamSubjectId = examSubjectId,
                        ObtainedMarks = score,
                        Grade = grade,
                        Remarks = string.IsNullOrWhiteSpace(note) ? null : note,
                        Status = targetStatus,
                        EnteredByUserId = currentUserId,
                        UpdatedAt = DateTime.UtcNow
                    });
                }
                else
                {
                    existing.ObtainedMarks = score;
                    existing.Grade = grade;
                    existing.Remarks = string.IsNullOrWhiteSpace(note) ? null : note;
                    existing.Status = targetStatus;
                    existing.EnteredByUserId = currentUserId;
                    existing.UpdatedAt = DateTime.UtcNow;
                }
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            TempData["SuccessMessage"] = targetStatus == "Submitted"
                ? "Marks saved and submitted for Admin review."
                : "Marks saved successfully.";
            return RedirectToAction(nameof(Index), new { examId });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TogglePublishResults(int examId)
        {
            var exam = await _context.Exams
                .Include(e => e.ExamSubjects)
                .FirstOrDefaultAsync(e => e.Id == examId);
            if (exam == null) return NotFound();

            var esIds = exam.ExamSubjects.Select(s => s.Id).ToList();
            var marks = await _context.Marks.Where(m => esIds.Contains(m.ExamSubjectId)).ToListAsync();

            if (!exam.AreResultsPublished && (!esIds.Any() || !marks.Any()))
            {
                TempData["ErrorMessage"] = "Cannot publish results before subject papers and student marks have been entered.";
                return RedirectToAction(nameof(Index), new { examId });
            }

            exam.AreResultsPublished = !exam.AreResultsPublished;
            foreach (var mark in marks)
            {
                mark.Status = exam.AreResultsPublished ? "Published" : "Submitted";
            }

            await _context.SaveChangesAsync();

            if (exam.AreResultsPublished)
            {
                var studentIds = marks.Select(m => m.StudentId).Distinct().ToList();
                var students = await _context.Students
                    .Include(s => s.StudentParents)
                        .ThenInclude(sp => sp.Parent)
                    .Where(s => studentIds.Contains(s.Id))
                    .ToListAsync();

                var recipientIds = new HashSet<string>();
                foreach (var st in students)
                {
                    if (!string.IsNullOrWhiteSpace(st.UserId)) recipientIds.Add(st.UserId);
                    foreach (var sp in st.StudentParents)
                    {
                        if (!string.IsNullOrWhiteSpace(sp.Parent?.UserId))
                            recipientIds.Add(sp.Parent.UserId);
                    }
                }

                await _notificationService.SendBulkNotificationsAsync(
                    recipientIds,
                    $"Results Published: {exam.ExamName}",
                    $"Examination results for {exam.ExamName} have been published. View your marks and report card.",
                    "Exam",
                    $"/Result?examId={exam.Id}",
                    _userManager.GetUserId(User));
            }

            TempData["SuccessMessage"] = $"Results for '{exam.ExamName}' are now {(exam.AreResultsPublished ? "Published" : "Unpublished")}.";
            return RedirectToAction(nameof(Index), new { examId });
        }

        [HttpGet]
        public async Task<IActionResult> ReportCard(int id, int? examId)
        {
            var student = await _context.Students
                .Include(s => s.AcademicClass)
                .Include(s => s.AcademicGroup)
                .Include(s => s.Section)
                    .ThenInclude(sec => sec!.ClassTeacher)
                .Include(s => s.StudentParents)
                    .ThenInclude(sp => sp.Parent)
                .FirstOrDefaultAsync(s => s.Id == id);

            if (student == null) return NotFound();

            var isAdmin = User.IsInRole("Admin");
            var isTeacher = User.IsInRole("Teacher");
            var userId = _userManager.GetUserId(User);
            var email = User.Identity?.Name;

            if (isAdmin)
            {
                // Authorized
            }
            else if (isTeacher)
            {
                var scope = await _portalResolver.ResolveCurrentTeacherScopeAsync(User);
                if (scope == null || !scope.CoversStudent(student))
                {
                    return Forbid();
                }
            }
            else if (User.IsInRole("Student"))
            {
                var currentStudent = await _portalResolver.ResolveStudentAsync(User, activeOnly: true, includeHierarchy: false);
                if (currentStudent == null || currentStudent.Id != student.Id) return Forbid();
            }
            else
            {
                var children = await _portalResolver.ResolveAccessibleStudentIdsAsync(User, activeOnly: true);
                if (!children.Contains(student.Id)) return Forbid();
            }

            var marksQuery = _context.Marks
                .Include(m => m.ExamSubject)
                    .ThenInclude(es => es!.Exam)
                .Include(m => m.ExamSubject)
                    .ThenInclude(es => es!.Subject)
                .Where(m => m.StudentId == id);

            if (!isAdmin && !isTeacher)
            {
                marksQuery = marksQuery.Where(m => m.ExamSubject != null && m.ExamSubject.Exam != null && m.ExamSubject.Exam.AreResultsPublished);
            }

            if (examId.HasValue && examId.Value > 0)
            {
                marksQuery = marksQuery.Where(m => m.ExamSubject != null && m.ExamSubject.ExamId == examId.Value);
            }

            var marks = await marksQuery.ToListAsync();
            var items = marks.Select(m =>
            {
                var max = m.ExamSubject?.MaximumMarks ?? 100m;
                var pct = max > 0 ? Math.Round((m.ObtainedMarks / max) * 100m, 2) : 0m;
                return new ResultViewModel
                {
                    Id = m.Id,
                    StudentId = student.Id,
                    StudentName = $"{student.FirstName} {student.LastName}",
                    AdmissionNumber = student.AdmissionNumber,
                    ExamId = m.ExamSubject?.ExamId ?? 0,
                    ExamName = m.ExamSubject?.Exam?.ExamName ?? "-",
                    SubjectName = m.ExamSubject?.Subject?.Name ?? "-",
                    MaximumMarks = max,
                    PassingMarks = m.ExamSubject?.PassingMarks ?? 0m,
                    ObtainedMarks = m.ObtainedMarks,
                    Percentage = pct,
                    Grade = m.Grade ?? CalculateGrade(m.ObtainedMarks, max, m.ExamSubject?.PassingMarks ?? 0m),
                    Remarks = m.Remarks
                };
            }).ToList();

            ViewBag.Student = student;
            ViewBag.TotalMax = items.Sum(i => i.MaximumMarks);
            ViewBag.TotalObtained = items.Sum(i => i.ObtainedMarks);
            ViewBag.OverallPercentage = ViewBag.TotalMax > 0
                ? Math.Round(((decimal)ViewBag.TotalObtained / (decimal)ViewBag.TotalMax) * 100m, 2)
                : 0m;

            return View(items);
        }

        private static string CalculateGrade(decimal obtained, decimal maximum, decimal passing)
        {
            if (maximum <= 0) return "-";
            if (obtained < passing) return "F";
            var pct = (obtained / maximum) * 100m;
            return pct switch
            {
                >= 90m => "A+",
                >= 80m => "A",
                >= 70m => "B+",
                >= 60m => "B",
                >= 50m => "C",
                _ => "D"
            };
        }
    }
}
