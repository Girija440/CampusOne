using System.Text;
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
    public class ReportController : Controller
    {
        private readonly IReportService _reportService;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public ReportController(
            IReportService reportService,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _reportService = reportService;
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index(
            int? academicYearId = null,
            int? classId = null,
            int? sectionId = null,
            int? subjectId = null,
            int? studentId = null,
            DateTime? dateFrom = null,
            DateTime? dateTo = null,
            string? tab = null)
        {
            var role = ResolveRole();
            var userId = _userManager.GetUserId(User);
            var email = User.Identity?.Name;

            var filters = new ReportFilterViewModel
            {
                AcademicYearId = academicYearId,
                ClassId = classId,
                SectionId = sectionId,
                SubjectId = subjectId,
                StudentId = studentId,
                DateFrom = dateFrom,
                DateTo = dateTo,
                ActiveTab = string.IsNullOrWhiteSpace(tab) ? "overview" : tab.Trim().ToLowerInvariant()
            };

            var model = await _reportService.BuildReportAsync(role, userId, email, filters);
            await PopulateFilterLookupsAsync(role, userId, email);
            return View(model);
        }

        [HttpGet]
        public async Task<IActionResult> ExportCsv(
            string reportType = "overview",
            int? academicYearId = null,
            int? classId = null,
            int? sectionId = null,
            int? subjectId = null,
            int? studentId = null,
            DateTime? dateFrom = null,
            DateTime? dateTo = null)
        {
            var role = ResolveRole();
            var type = (reportType ?? "overview").Trim().ToLowerInvariant();

            if (type == "fees" && role == "Teacher") return Forbid();
            if (type == "strength" && role is not ("Admin" or "Teacher")) return Forbid();

            var filters = new ReportFilterViewModel
            {
                AcademicYearId = academicYearId,
                ClassId = classId,
                SectionId = sectionId,
                SubjectId = subjectId,
                StudentId = studentId,
                DateFrom = dateFrom,
                DateTo = dateTo
            };

            var report = await _reportService.BuildReportAsync(role, _userManager.GetUserId(User), User.Identity?.Name, filters);
            var sb = new StringBuilder();

            switch (type)
            {
                case "strength":
                    sb.AppendLine("Standard,Sections,ActiveStudents");
                    foreach (var row in report.ClassStrengths)
                        sb.AppendLine($"{Csv(row.ClassName)},{row.SectionCount},{row.StudentCount}");
                    break;

                case "attendance":
                    sb.AppendLine("Group,Present,Absent,Late,Total,PresentPercent");
                    foreach (var row in report.AttendanceBreakdown)
                        sb.AppendLine($"{Csv(row.GroupLabel)},{row.PresentCount},{row.AbsentCount},{row.LateCount},{row.TotalCount},{row.PresentPercent:0.0}%");
                    break;

                case "performance":
                    sb.AppendLine("Standard,Subject,Entries,AveragePercent,HighestPercent,PassRatePercent");
                    foreach (var row in report.SubjectPerformance)
                        sb.AppendLine($"{Csv(row.ClassName)},{Csv(row.SubjectName)},{row.EntriesCount},{row.AveragePercent:0.0}%,{row.HighestPercent:0.0}%,{row.PassRatePercent:0.0}%");
                    break;

                case "fees":
                    sb.AppendLine("Student,AdmissionNumber,Standard,FeeName,TotalAmount,PaidAmount,BalanceAmount,DueDate,Status");
                    foreach (var row in report.FeeSummary)
                        sb.AppendLine($"{Csv(row.StudentName)},{Csv(row.AdmissionNumber)},{Csv(row.ClassName)},{Csv(row.FeeName)},{row.TotalAmount:0.00},{row.PaidAmount:0.00},{row.BalanceAmount:0.00},{row.DueDate:yyyy-MM-dd},{Csv(row.Status)}");
                    break;

                case "assignments":
                    sb.AppendLine("Title,ClassSection,Subject,Teacher,DueDate,Eligible,Submitted,Evaluated,CompletionPercent,Status,MarksObtained,MaxMarks");
                    foreach (var row in report.AssignmentProgress)
                        sb.AppendLine($"{Csv(row.Title)},{Csv(row.ClassSection)},{Csv(row.SubjectName)},{Csv(row.TeacherName)},{row.DueDate:yyyy-MM-dd},{row.EligibleCount},{row.SubmittedCount},{row.EvaluatedCount},{row.CompletionPercent:0.0}%,{Csv(row.StudentStatus ?? "-")},{row.MarksObtained?.ToString("0.##") ?? "-"},{row.MaxMarks:0.##}");
                    break;

                default:
                    sb.AppendLine("Metric,Value");
                    sb.AppendLine($"Role Scope,{Csv(report.RoleScope)}");
                    sb.AppendLine($"Active Students,{report.TotalStudents}");
                    if (role == "Admin")
                    {
                        sb.AppendLine($"Active Teachers,{report.TotalTeachers}");
                        sb.AppendLine($"Active Parents,{report.TotalParents}");
                    }
                    sb.AppendLine($"Attendance Rate,{report.AttendanceRatePercent:0.0}%");
                    sb.AppendLine($"Average Exam Score,{report.AverageExamPercent:0.0}%");
                    sb.AppendLine($"Assignments Count,{report.TotalAssignments}");
                    if (role is "Admin" or "Parent" or "Student")
                    {
                        sb.AppendLine($"Total Fee Billed,{report.TotalFeeBilled:0.00}");
                        sb.AppendLine($"Total Fee Collected,{report.TotalFeeCollected:0.00}");
                        sb.AppendLine($"Total Fee Pending,{report.TotalFeePending:0.00}");
                    }
                    break;
            }

            var preamble = Encoding.UTF8.GetPreamble();
            var bytes = Encoding.UTF8.GetBytes(sb.ToString());
            var payload = new byte[preamble.Length + bytes.Length];
            Buffer.BlockCopy(preamble, 0, payload, 0, preamble.Length);
            Buffer.BlockCopy(bytes, 0, payload, preamble.Length, bytes.Length);

            var fileName = $"CampusOne_{type}_report_{DateTime.Now:yyyyMMdd_HHmm}.csv";
            return File(payload, "text/csv; charset=utf-8", fileName);
        }

        private string ResolveRole()
        {
            if (User.IsInRole("Admin")) return "Admin";
            if (User.IsInRole("Teacher")) return "Teacher";
            if (User.IsInRole("Student")) return "Student";
            return "Parent";
        }

        private async Task PopulateFilterLookupsAsync(string role, string? userId, string? email)
        {
            ViewBag.AcademicYears = await _context.AcademicYears
                .OrderByDescending(y => y.IsCurrent)
                .ThenByDescending(y => y.StartDate)
                .ToListAsync();

            var classQuery = _context.AcademicClasses.Where(c => c.IsActive);
            if (role == "Teacher")
            {
                var teacher = await _context.Teachers.FirstOrDefaultAsync(t => t.UserId == userId || (email != null && t.Email == email));
                var classIds = teacher == null
                    ? new List<int>()
                    : await _context.TeacherAssignments.Where(ta => ta.TeacherId == teacher.Id).Select(ta => ta.AcademicClassId)
                        .Union(_context.Timetables.Where(t => t.TeacherId == teacher.Id).Select(t => t.AcademicClassId))
                        .Union(_context.Sections.Where(s => s.ClassTeacherId == teacher.Id).Select(s => s.AcademicClassId))
                        .Distinct()
                        .ToListAsync();
                classQuery = classQuery.Where(c => classIds.Contains(c.Id));
            }
            else if (role is "Student" or "Parent")
            {
                ViewBag.Classes = Array.Empty<AcademicClass>();
                ViewBag.Sections = Array.Empty<Section>();
                ViewBag.Subjects = await _context.Subjects.Include(s => s.AcademicClass).Where(s => s.IsActive).OrderBy(s => s.Name).ToListAsync();

                if (role == "Parent")
                {
                    var parent = await _context.Parents
                        .Include(p => p.StudentParents)
                            .ThenInclude(sp => sp.Student)
                                .ThenInclude(s => s!.AcademicClass)
                        .FirstOrDefaultAsync(p => p.UserId == userId || (email != null && p.Email == email));
                    ViewBag.ParentChildren = parent?.StudentParents
                        .Where(sp => sp.Student != null && sp.Student.IsActive)
                        .Select(sp => sp.Student!)
                        .OrderBy(s => s.FirstName)
                        .ToList() ?? new List<Student>();
                }
                return;
            }

            var classes = await classQuery
                .OrderBy(c => c.DisplayOrder == 0 ? int.MaxValue : c.DisplayOrder)
                .ThenBy(c => c.Name)
                .ToListAsync();
            var allowedIds = classes.Select(c => c.Id).ToList();

            ViewBag.Classes = classes;
            ViewBag.Sections = await _context.Sections
                .Include(s => s.AcademicClass)
                .Where(s => s.IsActive && allowedIds.Contains(s.AcademicClassId))
                .OrderBy(s => s.AcademicClass!.DisplayOrder)
                .ThenBy(s => s.Name)
                .ToListAsync();
            ViewBag.Subjects = await _context.Subjects
                .Include(s => s.AcademicClass)
                .Where(s => s.IsActive && allowedIds.Contains(s.AcademicClassId))
                .OrderBy(s => s.AcademicClass!.DisplayOrder)
                .ThenBy(s => s.Name)
                .ToListAsync();
        }

        private static string Csv(string? input)
        {
            var val = (input ?? string.Empty).Replace("\r", " ").Replace("\n", " ");
            var trimmed = val.TrimStart();
            if (trimmed.StartsWith('=') || trimmed.StartsWith('+') || trimmed.StartsWith('-') || trimmed.StartsWith('@') || trimmed.StartsWith('\t'))
            {
                val = "'" + val;
            }
            return $"\"{val.Replace("\"", "\"\"")}\"";
        }
    }
}

