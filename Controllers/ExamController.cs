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
        private readonly IPortalUserResolver _portalResolver;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public ExamController(
            IExamService examService,
            IAcademicService academicService,
            IPortalUserResolver portalResolver,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _examService = examService;
            _academicService = academicService;
            _portalResolver = portalResolver;
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var exams = (await _examService.GetAllExamsAsync()).AsEnumerable();

            if (User.IsInRole("Admin"))
            {
                // Full access
            }
            else if (User.IsInRole("Teacher"))
            {
                var scope = await _portalResolver.ResolveCurrentTeacherScopeAsync(User);
                exams = scope == null
                    ? Array.Empty<Exam>()
                    : exams.Where(e => scope.CoversSection(e.AcademicClassId, e.SectionId)
                                       || e.ExamSubjects.Any(es => scope.CoversExamSubject(e.AcademicClassId, e.SectionId, es.SubjectId)));
            }
            else if (User.IsInRole("Student"))
            {
                var student = await _portalResolver.ResolveStudentAsync(User, activeOnly: true, includeHierarchy: false);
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
                var children = await _portalResolver.ResolveParentChildrenAsync(User, activeOnly: true);
                exams = exams.Where(e =>
                    e.IsPublished &&
                    children.Any(c =>
                        e.AcademicClassId == c.AcademicClassId &&
                        (!e.AcademicGroupId.HasValue || e.AcademicGroupId == c.AcademicGroupId) &&
                        (!e.SectionId.HasValue || e.SectionId == c.SectionId)));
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

            if (User.IsInRole("Admin"))
            {
                // Full access
            }
            else if (User.IsInRole("Teacher"))
            {
                var scope = await _portalResolver.ResolveCurrentTeacherScopeAsync(User);
                var allowed = scope != null && (
                    scope.CoversSection(exam.AcademicClassId, exam.SectionId) ||
                    exam.ExamSubjects.Any(es => scope.CoversExamSubject(exam.AcademicClassId, exam.SectionId, es.SubjectId)));
                if (!allowed) return Forbid();
            }
            else
            {
                if (!exam.IsPublished) return Forbid();

                if (User.IsInRole("Student"))
                {
                    var student = await _portalResolver.ResolveStudentAsync(User, activeOnly: true, includeHierarchy: false);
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
                    var children = await _portalResolver.ResolveParentChildrenAsync(User, activeOnly: true);
                    var allowed = children.Any(c =>
                        exam.AcademicClassId == c.AcademicClassId &&
                        (!exam.AcademicGroupId.HasValue || exam.AcademicGroupId == c.AcademicGroupId) &&
                        (!exam.SectionId.HasValue || exam.SectionId == c.SectionId));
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
            return View(new ExamFormViewModel
            {
                StartDate = DateTime.Today.AddDays(7),
                EndDate = DateTime.Today.AddDays(14),
                ExamType = "Mid-Term"
            });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ExamFormViewModel model)
        {
            await ValidateExamFormAsync(model);
            if (!ModelState.IsValid)
            {
                await PopulateLookupsAsync();
                return View(model);
            }

            var exam = new Exam
            {
                ExamName = model.ExamName.Trim(),
                ExamType = string.IsNullOrWhiteSpace(model.ExamType) ? "Regular" : model.ExamType.Trim(),
                AcademicYearId = model.AcademicYearId,
                AcademicClassId = model.AcademicClassId,
                AcademicGroupId = model.AcademicGroupId > 0 ? model.AcademicGroupId : null,
                SectionId = model.SectionId > 0 ? model.SectionId : null,
                StartDate = model.StartDate.Date,
                EndDate = model.EndDate.Date,
                IsPublished = model.IsPublished,
                AreResultsPublished = false,
                Status = model.IsPublished ? "Published" : "Scheduled"
            };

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
            return View(new ExamFormViewModel
            {
                Id = exam.Id,
                ExamName = exam.ExamName,
                ExamType = exam.ExamType,
                AcademicYearId = exam.AcademicYearId,
                AcademicClassId = exam.AcademicClassId,
                AcademicGroupId = exam.AcademicGroupId,
                SectionId = exam.SectionId,
                StartDate = exam.StartDate,
                EndDate = exam.EndDate,
                IsPublished = exam.IsPublished
            });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(ExamFormViewModel model)
        {
            await ValidateExamFormAsync(model);
            if (!ModelState.IsValid)
            {
                await PopulateLookupsAsync();
                return View(model);
            }

            var existing = await _context.Exams.FindAsync(model.Id);
            if (existing == null) return NotFound();

            existing.ExamName = model.ExamName.Trim();
            existing.ExamType = string.IsNullOrWhiteSpace(model.ExamType) ? "Regular" : model.ExamType.Trim();
            existing.AcademicYearId = model.AcademicYearId;
            existing.AcademicClassId = model.AcademicClassId;
            existing.AcademicGroupId = model.AcademicGroupId > 0 ? model.AcademicGroupId : null;
            existing.SectionId = model.SectionId > 0 ? model.SectionId : null;
            existing.StartDate = model.StartDate.Date;
            existing.EndDate = model.EndDate.Date;
            existing.IsPublished = model.IsPublished;
            if (!existing.AreResultsPublished)
            {
                existing.Status = model.IsPublished ? "Published" : "Scheduled";
            }

            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Examination '{existing.ExamName}' updated.";
            return RedirectToAction(nameof(Details), new { id = existing.Id });
        }

        private async Task ValidateExamFormAsync(ExamFormViewModel model)
        {
            if (model.EndDate < model.StartDate)
            {
                ModelState.AddModelError(nameof(model.EndDate), "End date must be on or after start date.");
            }

            if (!await _context.AcademicYears.AnyAsync(y => y.Id == model.AcademicYearId))
            {
                ModelState.AddModelError(nameof(model.AcademicYearId), "Selected academic year does not exist.");
            }

            if (!await _context.AcademicClasses.AnyAsync(c => c.Id == model.AcademicClassId))
            {
                ModelState.AddModelError(nameof(model.AcademicClassId), "Selected standard does not exist.");
            }

            if (model.AcademicGroupId is > 0 &&
                !await _context.AcademicGroups.AnyAsync(g => g.Id == model.AcademicGroupId.Value && g.AcademicClassId == model.AcademicClassId))
            {
                ModelState.AddModelError(nameof(model.AcademicGroupId), "Selected stream does not belong to the chosen standard.");
            }

            if (model.SectionId is > 0 &&
                !await _context.Sections.AnyAsync(s => s.Id == model.SectionId.Value && s.AcademicClassId == model.AcademicClassId))
            {
                ModelState.AddModelError(nameof(model.SectionId), "Selected section does not belong to the chosen standard.");
            }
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
