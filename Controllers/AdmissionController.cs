using System.Security.Cryptography;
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
    public class AdmissionController : Controller
    {
        private readonly IAdmissionService _admissionService;
        private readonly IPortalUserResolver _portalResolver;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _environment;
        private readonly IConfiguration _configuration;

        private static readonly HashSet<string> AllowedPhotoExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png"
        };

        private static readonly HashSet<string> AllowedDocumentExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            ".pdf", ".jpg", ".jpeg", ".png"
        };

        public AdmissionController(
            IAdmissionService admissionService,
            IPortalUserResolver portalResolver,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            IWebHostEnvironment environment,
            IConfiguration configuration)
        {
            _admissionService = admissionService;
            _portalResolver = portalResolver;
            _context = context;
            _userManager = userManager;
            _environment = environment;
            _configuration = configuration;
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> Apply()
        {
            await PopulateLookupsAsync();
            return View(new AdmissionViewModel());
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(20 * 1024 * 1024)]
        public async Task<IActionResult> Apply(AdmissionViewModel model)
        {
            var maxPhotoBytes = _configuration.GetValue<long?>("FileStorage:MaxPhotoSizeBytes") ?? 2 * 1024 * 1024;
            var maxDocBytes = _configuration.GetValue<long?>("FileStorage:MaxDocumentSizeBytes") ?? 5 * 1024 * 1024;

            ValidateFile(model.StudentPhoto, nameof(model.StudentPhoto), AllowedPhotoExtensions, maxPhotoBytes, "Student Photo must be JPG/PNG up to 2 MB.");
            ValidateFile(model.BirthCertificate, nameof(model.BirthCertificate), AllowedDocumentExtensions, maxDocBytes, "Birth Certificate must be PDF/JPG/PNG up to 5 MB.");
            ValidateFile(model.TransferCertificate, nameof(model.TransferCertificate), AllowedDocumentExtensions, maxDocBytes, "Transfer Certificate must be PDF/JPG/PNG up to 5 MB.");
            ValidateFile(model.AcademicRecords, nameof(model.AcademicRecords), AllowedDocumentExtensions, maxDocBytes, "Academic Records must be PDF/JPG/PNG up to 5 MB.");

            if (!await _context.AcademicYears.AnyAsync(y => y.Id == model.AcademicYearId))
            {
                ModelState.AddModelError(nameof(model.AcademicYearId), "Please select a valid academic year.");
            }
            if (!await _context.AcademicClasses.AnyAsync(c => c.Id == model.AcademicClassId))
            {
                ModelState.AddModelError(nameof(model.AcademicClassId), "Please select a valid applying class.");
            }

            if (!ModelState.IsValid)
            {
                await PopulateLookupsAsync();
                return View(model);
            }

            var currentUserId = User.Identity?.IsAuthenticated == true ? _userManager.GetUserId(User) : null;
            var savedFilePaths = new List<string>();

            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var applicationNumber = await GenerateNextApplicationNumberAsync();
                var trackingToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(12));

                var admission = new Admission
                {
                    ApplicationNumber = applicationNumber,
                    FirstName = model.FirstName.Trim(),
                    LastName = model.LastName.Trim(),
                    DateOfBirth = model.DateOfBirth ?? DateTime.Today.AddYears(-6),
                    Gender = model.Gender.Trim(),
                    Nationality = string.IsNullOrWhiteSpace(model.Nationality) ? null : model.Nationality.Trim(),
                    BloodGroup = string.IsNullOrWhiteSpace(model.BloodGroup) ? null : model.BloodGroup.Trim(),
                    AcademicYearId = model.AcademicYearId,
                    AcademicClassId = model.AcademicClassId,
                    PreviousSchool = string.IsNullOrWhiteSpace(model.PreviousSchool) ? null : model.PreviousSchool.Trim(),
                    GuardianName = model.GuardianName.Trim(),
                    GuardianRelationship = model.GuardianRelationship.Trim(),
                    GuardianMobile = model.GuardianMobile.Trim(),
                    AlternateMobile = string.IsNullOrWhiteSpace(model.AlternateMobile) ? null : model.AlternateMobile.Trim(),
                    GuardianEmail = string.IsNullOrWhiteSpace(model.GuardianEmail) ? null : model.GuardianEmail.Trim(),
                    GuardianOccupation = string.IsNullOrWhiteSpace(model.GuardianOccupation) ? null : model.GuardianOccupation.Trim(),
                    Street = model.Street.Trim(),
                    Locality = string.IsNullOrWhiteSpace(model.Locality) ? null : model.Locality.Trim(),
                    City = model.City.Trim(),
                    District = string.IsNullOrWhiteSpace(model.District) ? null : model.District.Trim(),
                    State = model.State.Trim(),
                    PinCode = model.PinCode.Trim(),
                    Status = "Submitted",
                    SubmittedAt = DateTime.UtcNow,
                    SubmittedByUserId = currentUserId,
                    TrackingToken = trackingToken
                };

                _context.Admissions.Add(admission);
                await _context.SaveChangesAsync();

                var uploadsRoot = Path.Combine(
                    _environment.ContentRootPath,
                    _configuration["FileStorage:AdmissionDocumentsPath"] ?? Path.Combine("App_Data", "AdmissionDocuments"),
                    applicationNumber);

                await TrySaveDocumentAsync(model.StudentPhoto, "StudentPhoto", admission.Id, uploadsRoot, savedFilePaths);
                await TrySaveDocumentAsync(model.BirthCertificate, "BirthCertificate", admission.Id, uploadsRoot, savedFilePaths);
                await TrySaveDocumentAsync(model.TransferCertificate, "TransferCertificate", admission.Id, uploadsRoot, savedFilePaths);
                await TrySaveDocumentAsync(model.AcademicRecords, "AcademicRecords", admission.Id, uploadsRoot, savedFilePaths);

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["ApplicationNumber"] = admission.ApplicationNumber;
                TempData["TrackingToken"] = admission.TrackingToken;
                TempData["SuccessMessage"] = $"Application {admission.ApplicationNumber} submitted successfully.";
                return RedirectToAction(nameof(Confirmation));
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                foreach (var filePath in savedFilePaths)
                {
                    if (System.IO.File.Exists(filePath))
                    {
                        System.IO.File.Delete(filePath);
                    }
                }

                ModelState.AddModelError(string.Empty, "Unable to submit your admission application right now. Please try again.");
                await PopulateLookupsAsync();
                return View(model);
            }
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Confirmation()
        {
            ViewBag.ApplicationNumber = TempData["ApplicationNumber"];
            ViewBag.TrackingToken = TempData["TrackingToken"];
            return View();
        }

        [HttpGet]
        [AllowAnonymous]
        public async Task<IActionResult> Track(string? applicationNumber, string? trackingToken)
        {
            var isAdmin = User.IsInRole("Admin");
            var currentUserId = User.Identity?.IsAuthenticated == true ? _userManager.GetUserId(User) : null;

            if (!string.IsNullOrEmpty(currentUserId))
            {
                ViewBag.MyApplications = await _context.Admissions
                    .Include(a => a.AcademicClass)
                    .Where(a => a.SubmittedByUserId == currentUserId)
                    .OrderByDescending(a => a.SubmittedAt)
                    .ToListAsync();
            }

            if (!string.IsNullOrWhiteSpace(applicationNumber))
            {
                var appNo = applicationNumber.Trim();
                var admission = await _context.Admissions
                    .Include(a => a.AcademicClass)
                    .Include(a => a.AcademicYear)
                    .FirstOrDefaultAsync(a => a.ApplicationNumber == appNo);

                var isOwner = admission != null
                    && !string.IsNullOrEmpty(currentUserId)
                    && admission.SubmittedByUserId == currentUserId;

                var tokenMatches = admission != null
                    && !string.IsNullOrWhiteSpace(trackingToken)
                    && !string.IsNullOrWhiteSpace(admission.TrackingToken)
                    && string.Equals(trackingToken.Trim(), admission.TrackingToken, StringComparison.OrdinalIgnoreCase);

                if (admission != null && (isAdmin || isOwner || tokenMatches))
                {
                    ViewBag.TrackedAdmission = admission;
                    ViewBag.ApplicationNumber = admission.ApplicationNumber;
                    ViewBag.ApplicationStatus = admission.Status;
                }
                else
                {
                    // Identical generic message prevents application number enumeration.
                    ViewBag.ErrorMessage = "Unable to find an admission matching those details, or you are not authorized to view it.";
                }
            }

            ViewBag.SearchApplicationNumber = applicationNumber;
            ViewBag.SearchTrackingToken = trackingToken;
            return View();
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Manage(string? status)
        {
            var admissions = await _admissionService.GetAllAdmissionsAsync();
            if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "All", StringComparison.OrdinalIgnoreCase))
            {
                admissions = admissions.Where(a => string.Equals(a.Status, status, StringComparison.OrdinalIgnoreCase));
            }

            ViewBag.SelectedStatus = status ?? "All";
            var model = admissions.Select(a => new AdmissionViewModel
            {
                Id = a.Id,
                ApplicationNumber = a.ApplicationNumber,
                FirstName = a.FirstName,
                LastName = a.LastName,
                GuardianName = a.GuardianName,
                GuardianMobile = a.GuardianMobile,
                Status = a.Status
            }).ToList();

            return View(model);
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Details(int id)
        {
            var admission = await _context.Admissions
                .Include(a => a.Documents)
                .Include(a => a.AcademicClass)
                .Include(a => a.AcademicYear)
                .FirstOrDefaultAsync(a => a.Id == id);
            if (admission == null) return NotFound();

            ViewBag.AdmissionEntity = admission;
            ViewBag.Sections = await _context.Sections
                .Where(s => s.AcademicClassId == admission.AcademicClassId)
                .OrderBy(s => s.Name)
                .ToListAsync();
            ViewBag.ConvertedStudent = await _context.Students.FirstOrDefaultAsync(s => s.AdmissionId == admission.Id);

            var model = new AdmissionViewModel
            {
                Id = admission.Id,
                ApplicationNumber = admission.ApplicationNumber,
                FirstName = admission.FirstName,
                LastName = admission.LastName,
                DateOfBirth = admission.DateOfBirth,
                Gender = admission.Gender,
                Nationality = admission.Nationality,
                BloodGroup = admission.BloodGroup,
                AcademicYearId = admission.AcademicYearId,
                AcademicClassId = admission.AcademicClassId,
                PreviousSchool = admission.PreviousSchool,
                GuardianName = admission.GuardianName,
                GuardianRelationship = admission.GuardianRelationship,
                GuardianMobile = admission.GuardianMobile,
                AlternateMobile = admission.AlternateMobile,
                GuardianEmail = admission.GuardianEmail,
                GuardianOccupation = admission.GuardianOccupation,
                Street = admission.Street,
                Locality = admission.Locality,
                City = admission.City,
                District = admission.District,
                State = admission.State,
                PinCode = admission.PinCode,
                Status = admission.Status,
                ReviewRemarks = admission.ReviewRemarks
            };

            return View(model);
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Approve(int id, int? sectionId, string? reviewRemarks)
        {
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var admission = await _context.Admissions.FirstOrDefaultAsync(a => a.Id == id);
                if (admission == null) return NotFound();

                var alreadyEnrolled = await _context.Students.AnyAsync(s => s.AdmissionId == admission.Id);
                if (admission.Status == "Approved" || alreadyEnrolled)
                {
                    TempData["ErrorMessage"] = "This application has already been approved and converted into a student record.";
                    return RedirectToAction(nameof(Details), new { id });
                }

                if (sectionId.HasValue)
                {
                    var validSection = await _context.Sections
                        .AnyAsync(s => s.Id == sectionId.Value && s.AcademicClassId == admission.AcademicClassId);
                    if (!validSection)
                    {
                        TempData["ErrorMessage"] = "Selected section does not belong to the applicant's applying class.";
                        return RedirectToAction(nameof(Details), new { id });
                    }
                }
                else
                {
                    sectionId = await _context.Sections
                        .Where(s => s.AcademicClassId == admission.AcademicClassId)
                        .OrderBy(s => s.Name)
                        .Select(s => (int?)s.Id)
                        .FirstOrDefaultAsync();
                }

                var guardianEmail = string.IsNullOrWhiteSpace(admission.GuardianEmail) ? null : admission.GuardianEmail.Trim();
                Parent? parent = null;

                if (!string.IsNullOrEmpty(admission.SubmittedByUserId))
                {
                    parent = await _context.Parents.FirstOrDefaultAsync(p => p.UserId == admission.SubmittedByUserId);
                }
                else
                {
                    // Only reuse an existing Parent if unlinked (UserId == null) or linked to an email-confirmed user
                    var candidateParents = await _context.Parents
                        .Where(p => (guardianEmail != null && p.Email == guardianEmail) || p.Mobile == admission.GuardianMobile)
                        .ToListAsync();

                    foreach (var cand in candidateParents)
                    {
                        if (string.IsNullOrEmpty(cand.UserId))
                        {
                            parent = cand;
                            break;
                        }

                        var linkedUser = await _userManager.FindByIdAsync(cand.UserId);
                        if (linkedUser != null && linkedUser.EmailConfirmed)
                        {
                            parent = cand;
                            break;
                        }
                    }
                }

                if (parent == null)
                {
                    string? parentUserId = admission.SubmittedByUserId;
                    if (string.IsNullOrEmpty(parentUserId) && guardianEmail != null)
                    {
                        var matchedUser = await _userManager.FindByEmailAsync(guardianEmail);
                        if (matchedUser != null && matchedUser.EmailConfirmed)
                        {
                            parentUserId = matchedUser.Id;
                        }
                    }

                    parent = new Parent
                    {
                        FullName = admission.GuardianName,
                        Mobile = admission.GuardianMobile,
                        Email = guardianEmail,
                        Occupation = admission.GuardianOccupation,
                        UserId = parentUserId
                    };
                    _context.Parents.Add(parent);
                    await _context.SaveChangesAsync();
                }

                var studentNumber = await GenerateNextStudentNumberAsync();
                var student = new Student
                {
                    AdmissionId = admission.Id,
                    AdmissionNumber = studentNumber,
                    FirstName = admission.FirstName,
                    LastName = admission.LastName,
                    DateOfBirth = admission.DateOfBirth,
                    Gender = admission.Gender,
                    AcademicClassId = admission.AcademicClassId,
                    SectionId = sectionId,
                    EnrollmentDate = DateTime.Today,
                    IsActive = true
                };
                _context.Students.Add(student);
                await _context.SaveChangesAsync();

                _context.StudentParents.Add(new StudentParent
                {
                    StudentId = student.Id,
                    ParentId = parent.Id,
                    Relationship = admission.GuardianRelationship,
                    IsPrimaryGuardian = true
                });

                admission.Status = "Approved";
                admission.ReviewedAt = DateTime.UtcNow;
                admission.ReviewedByUserId = _userManager.GetUserId(User);
                admission.ReviewRemarks = string.IsNullOrWhiteSpace(reviewRemarks)
                    ? $"Approved and enrolled as {student.AdmissionNumber}."
                    : reviewRemarks.Trim();

                if (!string.IsNullOrEmpty(admission.SubmittedByUserId))
                {
                    _context.Notifications.Add(new Notification
                    {
                        UserId = admission.SubmittedByUserId,
                        Title = $"Admission Approved ({admission.ApplicationNumber})",
                        Message = $"{admission.FirstName} {admission.LastName} has been approved and enrolled with Admission No. {student.AdmissionNumber}.",
                        NotificationType = "Admission",
                        CreatedAt = DateTime.UtcNow
                    });
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                TempData["SuccessMessage"] = $"Application approved. Student '{student.FirstName} {student.LastName}' created with Admission No. {student.AdmissionNumber}.";
                return RedirectToAction(nameof(Details), new { id });
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                TempData["ErrorMessage"] = "Failed to approve application and create student record. Transaction rolled back safely.";
                return RedirectToAction(nameof(Details), new { id });
            }
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateReview(int id, string status, string? reviewRemarks)
        {
            var allowedStatuses = new[] { "Under Review", "More Information Required", "Rejected" };
            if (!allowedStatuses.Contains(status))
            {
                TempData["ErrorMessage"] = "Invalid admission review status.";
                return RedirectToAction(nameof(Details), new { id });
            }

            if ((status == "Rejected" || status == "More Information Required") && string.IsNullOrWhiteSpace(reviewRemarks))
            {
                TempData["ErrorMessage"] = $"Please provide remarks when setting status to '{status}'.";
                return RedirectToAction(nameof(Details), new { id });
            }

            var admission = await _context.Admissions.FindAsync(id);
            if (admission == null) return NotFound();
            if (admission.Status == "Approved")
            {
                TempData["ErrorMessage"] = "Approved admissions cannot be reverted.";
                return RedirectToAction(nameof(Details), new { id });
            }

            admission.Status = status;
            admission.ReviewedAt = DateTime.UtcNow;
            admission.ReviewedByUserId = _userManager.GetUserId(User);
            admission.ReviewRemarks = string.IsNullOrWhiteSpace(reviewRemarks) ? null : reviewRemarks.Trim();

            if (!string.IsNullOrEmpty(admission.SubmittedByUserId))
            {
                _context.Notifications.Add(new Notification
                {
                    UserId = admission.SubmittedByUserId,
                    Title = $"Admission Update ({admission.ApplicationNumber})",
                    Message = $"Status changed to {status}. {(string.IsNullOrWhiteSpace(reviewRemarks) ? "" : $"Remarks: {reviewRemarks.Trim()}")}",
                    NotificationType = "Admission",
                    CreatedAt = DateTime.UtcNow
                });
            }

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = $"Application status updated to '{status}'.";
            return RedirectToAction(nameof(Details), new { id });
        }

        [Authorize]
        [HttpGet]
        public async Task<IActionResult> DownloadDocument(int id)
        {
            var doc = await _context.AdmissionDocuments
                .Include(d => d.Admission)
                .FirstOrDefaultAsync(d => d.Id == id);
            if (doc == null || doc.Admission == null) return NotFound();

            if (!User.IsInRole("Admin"))
            {
                var userId = _portalResolver.GetUserId(User);
                var isSubmitter = !string.IsNullOrEmpty(userId) && doc.Admission.SubmittedByUserId == userId;
                var isLinkedParent = false;

                if (!isSubmitter && !string.IsNullOrEmpty(userId))
                {
                    var linkedChildren = await _portalResolver.ResolveParentChildrenAsync(User, activeOnly: false);
                    isLinkedParent = linkedChildren.Any(s => s.AdmissionId == doc.AdmissionId);
                }

                if (!isSubmitter && !isLinkedParent) return Forbid();
            }

            var allowedRoot = Path.GetFullPath(Path.Combine(
                _environment.ContentRootPath,
                _configuration["FileStorage:AdmissionDocumentsPath"] ?? Path.Combine("App_Data", "AdmissionDocuments")));
            var fullPath = Path.GetFullPath(doc.StoragePath);

            if (!FileValidationHelper.IsPathWithinRoot(fullPath, allowedRoot) || !System.IO.File.Exists(fullPath))
            {
                return NotFound();
            }

            var safeName = Path.GetFileName(doc.OriginalFileName);
            return PhysicalFile(
                fullPath,
                "application/octet-stream",
                string.IsNullOrWhiteSpace(safeName) ? "document" : safeName);
        }

        private void ValidateFile(IFormFile? file, string fieldName, HashSet<string> allowedExt, long maxBytes, string msg)
        {
            if (file == null || file.Length == 0) return;

            var ext = Path.GetExtension(file.FileName);
            if (string.IsNullOrEmpty(ext) ||
                !allowedExt.Contains(ext) ||
                file.Length > maxBytes ||
                !FileValidationHelper.HasValidFileSignature(file, ext))
            {
                ModelState.AddModelError(fieldName, msg);
            }
        }

        private async Task TrySaveDocumentAsync(
            IFormFile? file,
            string documentType,
            int admissionId,
            string targetDir,
            List<string> savedFilePaths)
        {
            if (file == null || file.Length == 0) return;

            Directory.CreateDirectory(targetDir);
            var ext = Path.GetExtension(file.FileName);
            var storedName = $"{documentType}_{Guid.NewGuid():N}{ext}";
            var fullPath = Path.Combine(targetDir, storedName);

            await using (var stream = new FileStream(fullPath, FileMode.CreateNew))
            {
                await file.CopyToAsync(stream);
            }
            savedFilePaths.Add(fullPath);

            _context.AdmissionDocuments.Add(new AdmissionDocument
            {
                AdmissionId = admissionId,
                DocumentType = documentType,
                OriginalFileName = Path.GetFileName(file.FileName),
                StoredFileName = storedName,
                StoragePath = fullPath,
                ContentType = file.ContentType,
                FileSize = file.Length,
                UploadedAt = DateTime.UtcNow
            });
        }

        private async Task<string> GenerateNextApplicationNumberAsync()
        {
            var yearKey = DateTime.UtcNow.Year.ToString();
            var seq = await _context.AdmissionSequences.FirstOrDefaultAsync(s => s.YearKey == yearKey);
            if (seq == null)
            {
                seq = new AdmissionSequence { YearKey = yearKey, LastNumber = 0 };
                _context.AdmissionSequences.Add(seq);
            }
            seq.LastNumber += 1;
            await _context.SaveChangesAsync();
            return $"COA-{yearKey}-{seq.LastNumber:D5}";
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
                if (int.TryParse(code.Substring(prefix.Length), out var num) && num > maxSeq) maxSeq = num;
            }
            return $"{prefix}{(maxSeq + 1):D4}";
        }

        private async Task PopulateLookupsAsync()
        {
            ViewBag.AcademicYears = await _context.AcademicYears.OrderByDescending(y => y.IsCurrent).ThenByDescending(y => y.StartDate).ToListAsync();
            ViewBag.AcademicClasses = await _context.AcademicClasses
                .Include(c => c.AcademicYear)
                .Where(c => c.IsActive)
                .OrderBy(c => c.DisplayOrder == 0 ? int.MaxValue : c.DisplayOrder)
                .ThenBy(c => c.Name)
                .ToListAsync();
        }
    }
}
