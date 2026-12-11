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
        private readonly UserManager<ApplicationUser> _userManager;

        public ResultController(
            ApplicationDbContext context,
            INotificationService notificationService,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _notificationService = notificationService;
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

            if (User.IsInRole("Admin"))
            {
                // Full visibility
            }
            else if (User.IsInRole("Teacher"))
            {
                var userId = _userManager.GetUserId(User);
                var email = User.Identity?.Name;
                var teacher = await _context.Teachers.FirstOrDefaultAsync(t => t.UserId == userId || t.Email == email);
                var subjectIds = teacher == null
                    ? new List<int>()
                    : await _context.TeacherAssignments
                        .Where(ta => ta.TeacherId == teacher.Id)
                        .Select(ta => ta.SubjectId)
                        .Union(_context.Timetables.Where(t => t.TeacherId == teacher.Id).Select(t => t.SubjectId))
                        .Distinct()
                        .ToListAsync();

                marksQuery = marksQuery.Where(m => m.ExamSubject != null && subjectIds.Contains(m.ExamSubject.SubjectId));
            }
            else if (User.IsInRole("Student"))
            {
                var userId = _userManager.GetUserId(User);
                var email = User.Identity?.Name;
                var student = await _context.Students.FirstOrDefaultAsync(s => s.UserId == userId || (email != null && s.Email == email));
                if (student == null)
                {
                    ViewBag.Exams = Array.Empty<Exam>();
                    return View(new List<ResultViewModel>());
                }

                marksQuery = marksQuery.Where(m =>
                    m.StudentId == student.Id &&
                    m.ExamSubject != null &&
                    m.ExamSubject.Exam != null &&
                    m.ExamSubject.Exam.AreResultsPublished);
            }
            else
            {
                var userId = _userManager.GetUserId(User);
                var email = User.Identity?.Name;
                var parent = await _context.Parents
                    .Include(p => p.StudentParents)
                    .FirstOrDefaultAsync(p => p.UserId == userId || (email != null && p.Email == email));

                var childIds = parent?.StudentParents.Select(sp => sp.StudentId).ToList() ?? new List<int>();
                marksQuery = marksQuery.Where(m =>
                    childIds.Contains(m.StudentId) &&
                    m.ExamSubject != null &&
                    m.ExamSubject.Exam != null &&
                    m.ExamSubject.Exam.AreResultsPublished);
            }

            var marks = await marksQuery
                .OrderByDescending(m => m.UpdatedAt)
                .ToListAsync();

            ViewBag.Exams = await _context.Exams
                .Include(e => e.AcademicClass)
                .OrderByDescending(e => e.StartDate)
                .ToListAsync();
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
            Teacher? currentTeacher = null;
            if (!isAdmin)
            {
                var userId = _userManager.GetUserId(User);
                var email = User.Identity?.Name;
                currentTeacher = await _context.Teachers.FirstOrDefaultAsync(t => t.UserId == userId || t.Email == email);
                if (currentTeacher != null)
                {
                    allowedSubjectIds = await _context.TeacherAssignments
                        .Where(ta => ta.TeacherId == currentTeacher.Id)
                        .Select(ta => ta.SubjectId)
                        .Union(_context.Timetables.Where(t => t.TeacherId == currentTeacher.Id).Select(t => t.SubjectId))
                        .Distinct()
                        .ToListAsync();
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

                if (chosenExamSubject != null && !isAdmin && !allowedSubjectIds.Contains(chosenExamSubject.SubjectId))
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

                // If non-admin teacher has section-specific assignments for this subject, restrict to those sections
                if (!isAdmin && currentTeacher != null)
                {
                    var taSections = await _context.TeacherAssignments
                        .Where(ta => ta.TeacherId == currentTeacher.Id &&
                                     ta.AcademicClassId == exam.AcademicClassId &&
                                     ta.SubjectId == chosenExamSubject.SubjectId)
                        .Select(ta => ta.SectionId)
                        .ToListAsync();
                    var ttSections = await _context.Timetables
                        .Where(t => t.TeacherId == currentTeacher.Id &&
                                    t.AcademicClassId == exam.AcademicClassId &&
                                    t.SubjectId == chosenExamSubject.SubjectId)
                        .Select(t => (int?)t.SectionId)
                        .ToListAsync();

                    var combined = taSections.Concat(ttSections).ToList();
                    if (combined.Any() && !combined.Any(secId => secId == null))
                    {
                        var allowedSecIds = combined.Where(s => s.HasValue).Select(s => s!.Value).Distinct().ToList();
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

            if (examSubject == null) return NotFound();

            if (!User.IsInRole("Admin"))
            {
                var userId = _userManager.GetUserId(User);
                var email = User.Identity?.Name;
                var teacher = await _context.Teachers.FirstOrDefaultAsync(t => t.UserId == userId || t.Email == email);
                var assigned = teacher != null && (
                    await _context.TeacherAssignments.AnyAsync(ta => ta.TeacherId == teacher.Id && ta.SubjectId == examSubject.SubjectId) ||
                    await _context.Timetables.AnyAsync(t => t.TeacherId == teacher.Id && t.SubjectId == examSubject.SubjectId));

                if (!assigned) return Forbid();
            }

            if (studentIds.Length != obtainedMarks.Length)
            {
                TempData["ErrorMessage"] = "Invalid marks submission payload.";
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

            // Ensure no out-of-class / out-of-group student IDs are saved for this exam subject
            var exam = examSubject.Exam!;
            var mappedGroupIds = await _context.AcademicGroupSubjects
                .Where(gs => gs.SubjectId == examSubject.SubjectId)
                .Select(gs => gs.AcademicGroupId)
                .ToListAsync();
            var validStudentIds = await _context.Students
                .Where(s => s.IsActive &&
                            s.AcademicClassId == exam.AcademicClassId &&
                            studentIds.Contains(s.Id) &&
                            (!exam.AcademicGroupId.HasValue || s.AcademicGroupId == exam.AcademicGroupId.Value) &&
                            (!exam.SectionId.HasValue || s.SectionId == exam.SectionId.Value) &&
                            (mappedGroupIds.Count == 0 || !s.AcademicGroupId.HasValue || mappedGroupIds.Contains(s.AcademicGroupId.Value)))
                .Select(s => s.Id)
                .ToHashSetAsync();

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
                var teacher = await _context.Teachers.FirstOrDefaultAsync(t => t.UserId == userId || t.Email == email);
                var allowed = teacher != null && (
                    await _context.Sections.AnyAsync(s => s.ClassTeacherId == teacher.Id && s.Id == student.SectionId) ||
                    await _context.TeacherAssignments.AnyAsync(ta => ta.TeacherId == teacher.Id && ta.AcademicClassId == student.AcademicClassId) ||
                    await _context.Timetables.AnyAsync(t => t.TeacherId == teacher.Id && t.AcademicClassId == student.AcademicClassId));
                if (!allowed) return Forbid();
            }
            else if (User.IsInRole("Student"))
            {
                var isOwnStudent = (!string.IsNullOrEmpty(student.UserId) && student.UserId == userId) ||
                    (!string.IsNullOrEmpty(email) && string.Equals(student.Email, email, StringComparison.OrdinalIgnoreCase));
                if (!isOwnStudent) return Forbid();
            }
            else
            {
                var ownsChild = student.StudentParents.Any(sp =>
                    sp.Parent != null &&
                    ((!string.IsNullOrEmpty(sp.Parent.UserId) && sp.Parent.UserId == userId) ||
                     (!string.IsNullOrEmpty(email) && string.Equals(sp.Parent.Email, email, StringComparison.OrdinalIgnoreCase))));
                if (!ownsChild) return Forbid();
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
