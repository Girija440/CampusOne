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
    public class ExamController : Controller
    {
        private readonly IExamService _examService;
        private readonly IAcademicService _academicService;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public ExamController(
            IExamService examService,
            IAcademicService academicService,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _examService = examService;
            _academicService = academicService;
            _context = context;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index()
        {
            var exams = (await _examService.GetAllExamsAsync()).AsEnumerable();

            if (!User.IsInRole("Admin") && !User.IsInRole("Teacher"))
            {
                if (User.IsInRole("Student"))
                {
                    var userId = _userManager.GetUserId(User);
                    var email = User.Identity?.Name;
                    var student = await _context.Students.FirstOrDefaultAsync(s => s.UserId == userId || (email != null && s.Email == email));
                    exams = student == null
                        ? Array.Empty<Exam>()
                        : exams.Where(e =>
                            e.IsPublished &&
                            e.AcademicClassId == student.AcademicClassId &&
                            (!e.AcademicGroupId.HasValue || e.AcademicGroupId == student.AcademicGroupId) &&
                            (!e.SectionId.HasValue || e.SectionId == student.SectionId));
                }
                else
                {
                    var userId = _userManager.GetUserId(User);
                    var email = User.Identity?.Name;
                    var parent = await _context.Parents
                        .Include(p => p.StudentParents)
                            .ThenInclude(sp => sp.Student)
                        .FirstOrDefaultAsync(p => p.UserId == userId || (email != null && p.Email == email));
                    var children = parent?.StudentParents
                        .Where(sp => sp.Student != null)
                        .Select(sp => sp.Student!)
                        .ToList() ?? new List<Student>();

                    exams = exams.Where(e =>
                        e.IsPublished &&
                        children.Any(c =>
                            e.AcademicClassId == c.AcademicClassId &&
                            (!e.AcademicGroupId.HasValue || e.AcademicGroupId == c.AcademicGroupId) &&
                            (!e.SectionId.HasValue || e.SectionId == c.SectionId)));
                }
            }

            return View(exams.OrderByDescending(e => e.StartDate).ToList());
        }

        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var exam = await _context.Exams
                .Include(e => e.AcademicYear)
                .Include(e => e.AcademicClass)
                .Include(e => e.AcademicGroup)
                .Include(e => e.Section)
                .Include(e => e.ExamSubjects)
                    .ThenInclude(es => es.Subject)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (exam == null) return NotFound();

            if (!User.IsInRole("Admin") && !User.IsInRole("Teacher"))
            {
                if (!exam.IsPublished) return Forbid();

                var userId = _userManager.GetUserId(User);
                var email = User.Identity?.Name;
                if (User.IsInRole("Student"))
                {
                    var student = await _context.Students.FirstOrDefaultAsync(s => s.UserId == userId || (email != null && s.Email == email));
                    if (student == null ||
                        exam.AcademicClassId != student.AcademicClassId ||
                        (exam.AcademicGroupId.HasValue && exam.AcademicGroupId != student.AcademicGroupId) ||
                        (exam.SectionId.HasValue && exam.SectionId != student.SectionId))
                    {
                        return Forbid();
                    }
                }
                else
                {
                    var parent = await _context.Parents
                        .Include(p => p.StudentParents)
                            .ThenInclude(sp => sp.Student)
                        .FirstOrDefaultAsync(p => p.UserId == userId || (email != null && p.Email == email));
                    var allowed = parent?.StudentParents.Any(sp =>
                        sp.Student != null &&
                        exam.AcademicClassId == sp.Student.AcademicClassId &&
                        (!exam.AcademicGroupId.HasValue || exam.AcademicGroupId == sp.Student.AcademicGroupId) &&
                        (!exam.SectionId.HasValue || exam.SectionId == sp.Student.SectionId)) ?? false;
                    if (!allowed) return Forbid();
                }
            }

            ViewBag.ClassSubjects = await _academicService.GetApplicableSubjectsAsync(exam.AcademicClassId, exam.AcademicGroupId);

            return View(exam);
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            await PopulateLookupsAsync();
            return View(new Exam
            {
                StartDate = DateTime.Today.AddDays(7),
                EndDate = DateTime.Today.AddDays(14),
                ExamType = "Mid-Term",
                Status = "Scheduled"
            });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Exam exam)
        {
            if (exam.EndDate < exam.StartDate)
            {
                ModelState.AddModelError(nameof(exam.EndDate), "End date must be on or after start date.");
            }

            if (!ModelState.IsValid)
            {
                await PopulateLookupsAsync();
                return View(exam);
            }

            exam.ExamName = exam.ExamName.Trim();
            exam.ExamType = string.IsNullOrWhiteSpace(exam.ExamType) ? "Regular" : exam.ExamType.Trim();
            exam.Status = exam.IsPublished ? "Published" : "Scheduled";
            await _examService.CreateExamAsync(exam);

            TempData["SuccessMessage"] = $"Examination '{exam.ExamName}' created. Configure subjects below.";
            return RedirectToAction(nameof(Details), new { id = exam.Id });
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var exam = await _context.Exams.FindAsync(id);
            if (exam == null) return NotFound();
            await PopulateLookupsAsync();
            return View(exam);
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(Exam exam)
        {
            if (exam.EndDate < exam.StartDate)
            {
                ModelState.AddModelError(nameof(exam.EndDate), "End date must be on or after start date.");
            }

            if (!ModelState.IsValid)
            {
                await PopulateLookupsAsync();
                return View(exam);
            }

            var existing = await _context.Exams.FindAsync(exam.Id);
            if (existing == null) return NotFound();

            existing.ExamName = exam.ExamName.Trim();
            existing.ExamType = string.IsNullOrWhiteSpace(exam.ExamType) ? "Regular" : exam.ExamType.Trim();
            existing.AcademicYearId = exam.AcademicYearId;
            existing.AcademicClassId = exam.AcademicClassId;
            existing.AcademicGroupId = exam.AcademicGroupId > 0 ? exam.AcademicGroupId : null;
            existing.SectionId = exam.SectionId > 0 ? exam.SectionId : null;
            existing.StartDate = exam.StartDate;
            existing.EndDate = exam.EndDate;
            existing.IsPublished = exam.IsPublished;
            existing.Status = exam.IsPublished ? "Published" : "Scheduled";
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Examination '{existing.ExamName}' updated.";
            return RedirectToAction(nameof(Details), new { id = existing.Id });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> TogglePublish(int id)
        {
            var exam = await _context.Exams.FindAsync(id);
            if (exam == null) return NotFound();

            exam.IsPublished = !exam.IsPublished;
            exam.Status = exam.IsPublished ? "Published" : "Scheduled";
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Examination '{exam.ExamName}' is now {(exam.IsPublished ? "Published" : "Unpublished")}.";
            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddSubject(
            int examId,
            int subjectId,
            DateTime examDate,
            TimeSpan startTime,
            TimeSpan endTime,
            decimal maximumMarks,
            decimal passingMarks)
        {
            var exam = await _context.Exams.FindAsync(examId);
            if (exam == null) return NotFound();

            var subject = await _context.Subjects.FirstOrDefaultAsync(s => s.Id == subjectId);
            if (subject == null || subject.AcademicClassId != exam.AcademicClassId)
            {
                TempData["ErrorMessage"] = "Selected subject does not belong to this examination's standard.";
                return RedirectToAction(nameof(Details), new { id = examId });
            }

            if (exam.AcademicGroupId.HasValue)
            {
                var inGroup = await _context.AcademicGroupSubjects.AnyAsync(gs =>
                    gs.AcademicGroupId == exam.AcademicGroupId.Value && gs.SubjectId == subjectId);
                if (!inGroup)
                {
                    TempData["ErrorMessage"] = "Selected subject is not part of this examination's stream / group.";
                    return RedirectToAction(nameof(Details), new { id = examId });
                }
            }

            if (maximumMarks <= 0 || passingMarks < 0 || passingMarks > maximumMarks || endTime <= startTime)
            {
                TempData["ErrorMessage"] = "Invalid marks or exam time range.";
                return RedirectToAction(nameof(Details), new { id = examId });
            }

            var duplicate = await _context.ExamSubjects.AnyAsync(es => es.ExamId == examId && es.SubjectId == subjectId);
            if (duplicate)
            {
                TempData["ErrorMessage"] = "This subject is already configured for this examination.";
                return RedirectToAction(nameof(Details), new { id = examId });
            }

            _context.ExamSubjects.Add(new ExamSubject
            {
                ExamId = examId,
                SubjectId = subjectId,
                ExamDate = examDate,
                StartTime = startTime,
                EndTime = endTime,
                MaximumMarks = maximumMarks,
                PassingMarks = passingMarks
            });
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Subject '{subject.Name}' added to examination.";
            return RedirectToAction(nameof(Details), new { id = examId });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RemoveSubject(int id, int examId)
        {
            var es = await _context.ExamSubjects.FindAsync(id);
            if (es == null) return RedirectToAction(nameof(Details), new { id = examId });

            var hasMarks = await _context.Marks.AnyAsync(m => m.ExamSubjectId == id);
            if (hasMarks)
            {
                TempData["ErrorMessage"] = "Cannot remove an exam subject that already has student marks recorded.";
                return RedirectToAction(nameof(Details), new { id = examId });
            }

            _context.ExamSubjects.Remove(es);
            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Subject removed from examination.";
            return RedirectToAction(nameof(Details), new { id = examId });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id)
        {
            var exam = await _context.Exams.Include(e => e.ExamSubjects).FirstOrDefaultAsync(e => e.Id == id);
            if (exam == null) return NotFound();

            var esIds = exam.ExamSubjects.Select(s => s.Id).ToList();
            var hasMarks = await _context.Marks.AnyAsync(m => esIds.Contains(m.ExamSubjectId));
            if (hasMarks)
            {
                TempData["ErrorMessage"] = "Cannot delete an examination with recorded student marks.";
                return RedirectToAction(nameof(Index));
            }

            _context.ExamSubjects.RemoveRange(exam.ExamSubjects);
            _context.Exams.Remove(exam);
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Examination deleted.";
            return RedirectToAction(nameof(Index));
        }

        private async Task PopulateLookupsAsync()
        {
            ViewBag.AcademicYears = await _context.AcademicYears.OrderByDescending(y => y.StartDate).ToListAsync();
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
        }
    }
}
