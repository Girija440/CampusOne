using CampusOne.Interfaces;
using CampusOne.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CampusOne.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AcademicController : Controller
    {
        private readonly IAcademicService _academicService;
        private readonly ITeacherService _teacherService;

        public AcademicController(IAcademicService academicService, ITeacherService teacherService)
        {
            _academicService = academicService;
            _teacherService = teacherService;
        }

        // =====================================
        // ACADEMIC YEARS
        // =====================================

        [HttpGet]
        public async Task<IActionResult> AcademicYears()
        {
            var years = await _academicService.GetAllAcademicYearsAsync();
            return View(years);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateAcademicYear(string name, DateTime startDate, DateTime endDate, bool isCurrent)
        {
            if (string.IsNullOrWhiteSpace(name) || endDate <= startDate)
            {
                TempData["ErrorMessage"] = "Please provide a valid academic year name and date range (end date after start date).";
                return RedirectToAction(nameof(AcademicYears));
            }

            var created = await _academicService.CreateAcademicYearAsync(new AcademicYear
            {
                Name = name.Trim(),
                StartDate = startDate,
                EndDate = endDate,
                IsCurrent = isCurrent
            });

            TempData[created ? "SuccessMessage" : "ErrorMessage"] = created
                ? $"Academic Year '{name.Trim()}' created."
                : "Unable to create academic year.";
            return RedirectToAction(nameof(AcademicYears));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SetCurrentAcademicYear(int id)
        {
            var updated = await _academicService.SetCurrentAcademicYearAsync(id);
            TempData[updated ? "SuccessMessage" : "ErrorMessage"] = updated
                ? "Current academic year updated."
                : "Academic year not found.";
            return RedirectToAction(nameof(AcademicYears));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAcademicYear(int id)
        {
            var (success, error) = await _academicService.DeleteAcademicYearAsync(id);
            TempData[success ? "SuccessMessage" : "ErrorMessage"] = success
                ? "Academic year deleted."
                : (error ?? "Unable to delete academic year.");
            return RedirectToAction(nameof(AcademicYears));
        }

        // =====================================
        // CLASSES
        // =====================================

        [HttpGet]
        public async Task<IActionResult> Classes()
        {
            ViewBag.AcademicYears = await _academicService.GetAllAcademicYearsAsync();
            var classes = await _academicService.GetAllClassesAsync();
            return View(classes);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateClass(string name, int academicYearId, int displayOrder = 0, bool isHigherSecondary = false)
        {
            if (string.IsNullOrWhiteSpace(name) || academicYearId <= 0)
            {
                TempData["ErrorMessage"] = "Class name and Academic Year are required.";
                return RedirectToAction(nameof(Classes));
            }

            var created = await _academicService.CreateAcademicClassAsync(new AcademicClass
            {
                Name = name.Trim(),
                AcademicYearId = academicYearId,
                DisplayOrder = displayOrder,
                IsHigherSecondary = isHigherSecondary,
                IsActive = true
            });

            TempData[created ? "SuccessMessage" : "ErrorMessage"] = created
                ? $"Standard '{name.Trim()}' saved to CampusOneDB."
                : "Unable to create standard. A standard with that name may already exist in this academic year.";
            return RedirectToAction(nameof(Classes));
        }

        [HttpGet]
        public async Task<IActionResult> EditClass(int id)
        {
            var cls = (await _academicService.GetAllClassesAsync()).FirstOrDefault(c => c.Id == id);
            if (cls == null) return NotFound();
            ViewBag.AcademicYears = await _academicService.GetAllAcademicYearsAsync();
            return View(cls);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditClass(int id, string name, int academicYearId, int displayOrder = 0, bool isHigherSecondary = false, bool isActive = true)
        {
            if (string.IsNullOrWhiteSpace(name) || academicYearId <= 0)
            {
                TempData["ErrorMessage"] = "Class name and Academic Year are required.";
                return RedirectToAction(nameof(EditClass), new { id });
            }

            var updated = await _academicService.UpdateAcademicClassAsync(new AcademicClass
            {
                Id = id,
                Name = name.Trim(),
                AcademicYearId = academicYearId,
                DisplayOrder = displayOrder,
                IsHigherSecondary = isHigherSecondary,
                IsActive = isActive
            });

            TempData[updated ? "SuccessMessage" : "ErrorMessage"] = updated
                ? $"Standard '{name.Trim()}' updated."
                : "Unable to update standard. Ensure the name is unique for that academic year.";
            return RedirectToAction(nameof(Classes));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleClassActive(int id)
        {
            var (success, isActive) = await _academicService.ToggleClassActiveAsync(id);
            TempData[success ? "SuccessMessage" : "ErrorMessage"] = success
                ? $"Standard {(isActive ? "activated" : "deactivated")}."
                : "Standard not found.";
            return RedirectToAction(nameof(Classes));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteClass(int id)
        {
            var (success, error) = await _academicService.DeleteAcademicClassAsync(id);
            TempData[success ? "SuccessMessage" : "ErrorMessage"] = success
                ? "Class deleted."
                : (error ?? "Unable to delete class.");
            return RedirectToAction(nameof(Classes));
        }

        // =====================================
        // SECTIONS
        // =====================================

        [HttpGet]
        public async Task<IActionResult> Sections(int? classId = null)
        {
            ViewBag.Classes = await _academicService.GetAllClassesAsync();
            ViewBag.Groups = await _academicService.GetAllGroupsAsync();
            ViewBag.Teachers = (await _teacherService.GetAllTeachersAsync()).Where(t => t.IsActive).ToList();
            ViewBag.SelectedClassId = classId;

            var sections = await _academicService.GetAllSectionsAsync();
            if (classId.HasValue)
                sections = sections.Where(s => s.AcademicClassId == classId.Value).ToList();

            return View(sections);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateSection(string name, int academicClassId, int? academicGroupId = null, int? classTeacherId = null)
        {
            if (string.IsNullOrWhiteSpace(name) || academicClassId <= 0)
            {
                TempData["ErrorMessage"] = "Section name and Standard are required.";
                return RedirectToAction(nameof(Sections));
            }

            var (created, error) = await _academicService.CreateSectionDetailedAsync(new Section
            {
                Name = name.Trim(),
                AcademicClassId = academicClassId,
                AcademicGroupId = academicGroupId > 0 ? academicGroupId : null,
                ClassTeacherId = classTeacherId > 0 ? classTeacherId : null,
                IsActive = true
            });

            TempData[created ? "SuccessMessage" : "ErrorMessage"] = created
                ? $"Section '{name.Trim()}' created."
                : (error ?? "Unable to create section.");
            return RedirectToAction(nameof(Sections));
        }

        [HttpGet]
        public async Task<IActionResult> EditSection(int id)
        {
            var section = await _academicService.GetSectionByIdAsync(id);
            if (section == null) return NotFound();

            ViewBag.Classes = await _academicService.GetAllClassesAsync();
            ViewBag.Groups = await _academicService.GetAllGroupsAsync();
            ViewBag.Teachers = (await _teacherService.GetAllTeachersAsync()).Where(t => t.IsActive).ToList();
            return View(section);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditSection(int id, string name, int academicClassId, int? academicGroupId = null, int? classTeacherId = null, bool isActive = true)
        {
            if (string.IsNullOrWhiteSpace(name) || academicClassId <= 0)
            {
                TempData["ErrorMessage"] = "Section name and Standard are required.";
                return RedirectToAction(nameof(EditSection), new { id });
            }

            var (updated, error) = await _academicService.UpdateSectionAsync(new Section
            {
                Id = id,
                Name = name.Trim(),
                AcademicClassId = academicClassId,
                AcademicGroupId = academicGroupId > 0 ? academicGroupId : null,
                ClassTeacherId = classTeacherId > 0 ? classTeacherId : null,
                IsActive = isActive
            });

            TempData[updated ? "SuccessMessage" : "ErrorMessage"] = updated
                ? $"Section '{name.Trim()}' updated."
                : (error ?? "Unable to update section.");
            return RedirectToAction(nameof(Sections));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleSectionActive(int id)
        {
            var (success, isActive) = await _academicService.ToggleSectionActiveAsync(id);
            TempData[success ? "SuccessMessage" : "ErrorMessage"] = success
                ? $"Section {(isActive ? "activated" : "deactivated")}."
                : "Section not found.";
            return RedirectToAction(nameof(Sections));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteSection(int id)
        {
            var (success, error) = await _academicService.DeleteSectionAsync(id);
            TempData[success ? "SuccessMessage" : "ErrorMessage"] = success
                ? "Section deleted."
                : (error ?? "Unable to delete section.");
            return RedirectToAction(nameof(Sections));
        }

        // =====================================
        // GROUPS / STREAMS (11TH & 12TH STANDARD)
        // =====================================

        [HttpGet]
        public async Task<IActionResult> Groups(int? classId = null)
        {
            var classes = (await _academicService.GetAllClassesAsync()).ToList();
            var subjects = (await _academicService.GetAllSubjectsAsync()).Where(s => s.IsActive).ToList();
            var groups = (await _academicService.GetAllGroupsAsync()).ToList();

            if (classId.HasValue)
                groups = groups.Where(g => g.AcademicClassId == classId.Value).ToList();

            ViewBag.Classes = classes;
            ViewBag.Subjects = subjects;
            ViewBag.SelectedClassId = classId;
            return View(groups);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateGroup(string name, string? code, int academicClassId, List<int>? subjectIds)
        {
            if (string.IsNullOrWhiteSpace(name) || academicClassId <= 0)
            {
                TempData["ErrorMessage"] = "Stream / Group name and Standard are required.";
                return RedirectToAction(nameof(Groups));
            }

            var (created, error) = await _academicService.CreateGroupAsync(new AcademicGroup
            {
                Name = name.Trim(),
                Code = string.IsNullOrWhiteSpace(code) ? null : code.Trim(),
                AcademicClassId = academicClassId,
                IsActive = true
            }, subjectIds ?? new List<int>());

            TempData[created ? "SuccessMessage" : "ErrorMessage"] = created
                ? $"Stream '{name.Trim()}' created and mapped to subjects."
                : (error ?? "Unable to create stream.");
            return RedirectToAction(nameof(Groups));
        }

        [HttpGet]
        public async Task<IActionResult> EditGroup(int id)
        {
            var group = await _academicService.GetGroupByIdAsync(id);
            if (group == null) return NotFound();

            ViewBag.Classes = await _academicService.GetAllClassesAsync();
            ViewBag.Subjects = (await _academicService.GetAllSubjectsAsync()).Where(s => s.IsActive).ToList();
            return View(group);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditGroup(int id, string name, string? code, int academicClassId, List<int>? subjectIds, bool isActive = true)
        {
            if (string.IsNullOrWhiteSpace(name) || academicClassId <= 0)
            {
                TempData["ErrorMessage"] = "Stream / Group name and Standard are required.";
                return RedirectToAction(nameof(EditGroup), new { id });
            }

            var (updated, error) = await _academicService.UpdateGroupAsync(new AcademicGroup
            {
                Id = id,
                Name = name.Trim(),
                Code = string.IsNullOrWhiteSpace(code) ? null : code.Trim(),
                AcademicClassId = academicClassId,
                IsActive = isActive
            }, subjectIds ?? new List<int>());

            TempData[updated ? "SuccessMessage" : "ErrorMessage"] = updated
                ? $"Stream '{name.Trim()}' updated."
                : (error ?? "Unable to update stream.");
            return RedirectToAction(nameof(Groups));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleGroupActive(int id)
        {
            var (success, isActive) = await _academicService.ToggleGroupActiveAsync(id);
            TempData[success ? "SuccessMessage" : "ErrorMessage"] = success
                ? $"Stream {(isActive ? "activated" : "deactivated")}."
                : "Stream not found.";
            return RedirectToAction(nameof(Groups));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteGroup(int id)
        {
            var (success, error) = await _academicService.DeleteGroupAsync(id);
            TempData[success ? "SuccessMessage" : "ErrorMessage"] = success
                ? "Stream deleted."
                : (error ?? "Unable to delete stream.");
            return RedirectToAction(nameof(Groups));
        }

        // =====================================
        // SUBJECTS
        // =====================================

        [HttpGet]
        public async Task<IActionResult> Subjects(int? classId = null)
        {
            ViewBag.Classes = await _academicService.GetAllClassesAsync();
            ViewBag.SelectedClassId = classId;
            var subjects = await _academicService.GetAllSubjectsAsync();
            if (classId.HasValue)
                subjects = subjects.Where(s => s.AcademicClassId == classId.Value).ToList();
            return View(subjects);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateSubject(string name, string? subjectCode, int academicClassId)
        {
            if (string.IsNullOrWhiteSpace(name) || academicClassId <= 0)
            {
                TempData["ErrorMessage"] = "Subject name and Standard are required.";
                return RedirectToAction(nameof(Subjects));
            }

            var (created, error) = await _academicService.CreateSubjectDetailedAsync(new Subject
            {
                Name = name.Trim(),
                SubjectCode = string.IsNullOrWhiteSpace(subjectCode) ? null : subjectCode.Trim(),
                AcademicClassId = academicClassId,
                IsActive = true
            });

            TempData[created ? "SuccessMessage" : "ErrorMessage"] = created
                ? $"Subject '{name.Trim()}' assigned to selected standard."
                : (error ?? "Unable to create subject.");
            return RedirectToAction(nameof(Subjects), new { classId = academicClassId });
        }

        [HttpGet]
        public async Task<IActionResult> EditSubject(int id)
        {
            var subject = (await _academicService.GetAllSubjectsAsync()).FirstOrDefault(s => s.Id == id);
            if (subject == null) return NotFound();
            ViewBag.Classes = await _academicService.GetAllClassesAsync();
            return View(subject);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditSubject(int id, string name, string? subjectCode, int academicClassId, bool isActive = true)
        {
            if (string.IsNullOrWhiteSpace(name) || academicClassId <= 0)
            {
                TempData["ErrorMessage"] = "Subject name and Standard are required.";
                return RedirectToAction(nameof(EditSubject), new { id });
            }

            var (updated, error) = await _academicService.UpdateSubjectDetailedAsync(new Subject
            {
                Id = id,
                Name = name.Trim(),
                SubjectCode = string.IsNullOrWhiteSpace(subjectCode) ? null : subjectCode.Trim(),
                AcademicClassId = academicClassId,
                IsActive = isActive
            });

            TempData[updated ? "SuccessMessage" : "ErrorMessage"] = updated
                ? $"Subject '{name.Trim()}' updated."
                : (error ?? "Unable to update subject.");
            return RedirectToAction(nameof(Subjects), new { classId = academicClassId });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ToggleSubjectActive(int id)
        {
            var (success, isActive) = await _academicService.ToggleSubjectActiveAsync(id);
            TempData[success ? "SuccessMessage" : "ErrorMessage"] = success
                ? $"Subject {(isActive ? "activated" : "deactivated")}."
                : "Subject not found.";
            return RedirectToAction(nameof(Subjects));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteSubject(int id)
        {
            var (success, error) = await _academicService.DeleteSubjectAsync(id);
            TempData[success ? "SuccessMessage" : "ErrorMessage"] = success
                ? "Subject deleted."
                : (error ?? "Unable to delete subject.");
            return RedirectToAction(nameof(Subjects));
        }
    }
}
