using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using CampusOne.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Services
{
    public class ReportService : IReportService
    {
        private readonly ApplicationDbContext _context;

        public ReportService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<ReportDashboardViewModel> BuildReportAsync(
            string role,
            string? userId,
            string? email,
            ReportFilterViewModel filters)
        {
            var vm = new ReportDashboardViewModel
            {
                RoleScope = role,
                Filters = filters
            };

            var fromDate = filters.DateFrom?.Date;
            var toDate = filters.DateTo?.Date;

            var studentsQuery = _context.Students
                .Include(s => s.AcademicClass)
                .Include(s => s.Section)
                .ThenInclude(sec => sec!.ClassTeacher)
                .Where(s => s.IsActive);

            List<int> allowedClassIds = new();
            List<int> allowedStudentIds = new();
            HashSet<(int ClassId, int? SectionId)> teacherSectionPairs = new();
            HashSet<(int ClassId, int? GroupId, int? SectionId)> teacherGroupPairs = new();
            HashSet<(int ClassId, int? SectionId, int SubjectId)> teacherSubjectScopes = new();
            int? teacherId = null;

            if (role == "Admin")
            {
                vm.ScopeDescription = "School-wide analytics across enrollment, attendance, academic marks, assignments, and fees.";
                vm.TotalTeachers = await _context.Teachers.CountAsync(t => t.IsActive);
                vm.TotalParents = await _context.Parents.CountAsync(p => p.IsActive);
                vm.TotalClasses = await _context.AcademicClasses.CountAsync(c => c.IsActive);

                if (filters.AcademicYearId.HasValue)
                    studentsQuery = studentsQuery.Where(s => s.AcademicClass != null && s.AcademicClass.AcademicYearId == filters.AcademicYearId.Value);
                if (filters.ClassId.HasValue)
                    studentsQuery = studentsQuery.Where(s => s.AcademicClassId == filters.ClassId.Value);
                if (filters.SectionId.HasValue)
                    studentsQuery = studentsQuery.Where(s => s.SectionId == filters.SectionId.Value);
            }
            else if (role == "Teacher")
            {
                var teacher = string.IsNullOrWhiteSpace(userId)
                    ? null
                    : await _context.Teachers.FirstOrDefaultAsync(t => t.UserId == userId && t.IsActive);
                teacherId = teacher?.Id;
                vm.ScopeDescription = teacher != null
                    ? $"Teaching analytics for {teacher.FullName} ({teacher.EmployeeNumber})."
                    : "No linked teacher profile found.";

                if (teacher != null)
                {
                    var ctSecs = await _context.Sections
                        .Where(s => s.ClassTeacherId == teacher.Id && s.IsActive)
                        .Select(s => new { s.AcademicClassId, s.AcademicGroupId, s.Id })
                        .ToListAsync();
                    foreach (var sec in ctSecs)
                    {
                        teacherSectionPairs.Add((sec.AcademicClassId, sec.Id));
                        teacherGroupPairs.Add((sec.AcademicClassId, sec.AcademicGroupId, sec.Id));
                    }

                    var tas = await _context.TeacherAssignments
                        .Where(ta => ta.TeacherId == teacher.Id)
                        .Select(ta => new { ta.AcademicClassId, ta.AcademicGroupId, ta.SectionId, ta.SubjectId })
                        .ToListAsync();
                    foreach (var ta in tas)
                    {
                        teacherSectionPairs.Add((ta.AcademicClassId, ta.SectionId));
                        teacherGroupPairs.Add((ta.AcademicClassId, ta.AcademicGroupId, ta.SectionId));
                        teacherSubjectScopes.Add((ta.AcademicClassId, ta.SectionId, ta.SubjectId));
                    }

                    var tts = await _context.Timetables
                        .Where(t => t.TeacherId == teacher.Id)
                        .Select(t => new { t.AcademicClassId, t.AcademicGroupId, t.SectionId, t.SubjectId })
                        .ToListAsync();
                    foreach (var tt in tts)
                    {
                        teacherSectionPairs.Add((tt.AcademicClassId, tt.SectionId));
                        teacherGroupPairs.Add((tt.AcademicClassId, tt.AcademicGroupId, tt.SectionId));
                        teacherSubjectScopes.Add((tt.AcademicClassId, tt.SectionId, tt.SubjectId));
                    }

                    allowedClassIds = teacherSectionPairs.Select(p => p.ClassId).Distinct().ToList();
                }

                studentsQuery = studentsQuery.Where(s => allowedClassIds.Contains(s.AcademicClassId));
                if (filters.AcademicYearId.HasValue)
                    studentsQuery = studentsQuery.Where(s => s.AcademicClass != null && s.AcademicClass.AcademicYearId == filters.AcademicYearId.Value);
                if (filters.ClassId.HasValue)
                    studentsQuery = studentsQuery.Where(s => s.AcademicClassId == filters.ClassId.Value);
                if (filters.SectionId.HasValue)
                    studentsQuery = studentsQuery.Where(s => s.SectionId == filters.SectionId.Value);

                vm.TotalClasses = allowedClassIds.Count;
            }
            else if (role == "Student")
            {
                var student = string.IsNullOrWhiteSpace(userId)
                    ? null
                    : await _context.Students
                        .Include(s => s.AcademicClass)
                        .Include(s => s.Section)
                        .FirstOrDefaultAsync(s => s.UserId == userId && s.IsActive);

                vm.ScopeDescription = student != null
                    ? $"Personal academic, attendance, assignment, and fee report for {student.FirstName} {student.LastName} ({student.AdmissionNumber})."
                    : "No linked student profile found.";

                if (student != null)
                    allowedStudentIds.Add(student.Id);

                studentsQuery = studentsQuery.Where(s => allowedStudentIds.Contains(s.Id));
            }
            else
            {
                var parent = string.IsNullOrWhiteSpace(userId)
                    ? null
                    : await _context.Parents
                        .Include(p => p.StudentParents)
                            .ThenInclude(sp => sp.Student)
                        .FirstOrDefaultAsync(p => p.UserId == userId && p.IsActive);

                var childrenIds = parent?.StudentParents
                    .Where(sp => sp.Student != null && sp.Student.IsActive)
                    .Select(sp => sp.StudentId)
                    .ToList() ?? new List<int>();

                if (filters.StudentId.HasValue && childrenIds.Contains(filters.StudentId.Value))
                    allowedStudentIds = new List<int> { filters.StudentId.Value };
                else
                    allowedStudentIds = childrenIds;

                vm.ScopeDescription = parent != null
                    ? $"Parent report scoped to linked children of {parent.FullName}."
                    : "No linked parent profile found.";

                studentsQuery = studentsQuery.Where(s => allowedStudentIds.Contains(s.Id));
            }

            var scopedStudents = await studentsQuery.ToListAsync();
            if (role == "Teacher")
            {
                scopedStudents = scopedStudents
                    .Where(s =>
                        teacherGroupPairs.Contains((s.AcademicClassId, null, null)) ||
                        teacherGroupPairs.Contains((s.AcademicClassId, s.AcademicGroupId, null)) ||
                        (s.SectionId.HasValue && (teacherSectionPairs.Contains((s.AcademicClassId, s.SectionId.Value)) ||
                            teacherGroupPairs.Contains((s.AcademicClassId, s.AcademicGroupId, s.SectionId.Value)))))
                    .ToList();
            }
            var scopedStudentIds = scopedStudents.Select(s => s.Id).ToList();
            vm.TotalStudents = scopedStudents.Count;

            // 1. Class & Section Strengths (Admin / Teacher)
            if (role == "Admin" || role == "Teacher")
            {
                var sectionsQuery = _context.Sections
                    .Include(s => s.AcademicClass)
                    .Include(s => s.ClassTeacher)
                    .Where(s => s.IsActive);

                if (role == "Teacher")
                    sectionsQuery = sectionsQuery.Where(s => allowedClassIds.Contains(s.AcademicClassId));
                if (filters.AcademicYearId.HasValue)
                    sectionsQuery = sectionsQuery.Where(s => s.AcademicClass != null && s.AcademicClass.AcademicYearId == filters.AcademicYearId.Value);
                if (filters.ClassId.HasValue)
                    sectionsQuery = sectionsQuery.Where(s => s.AcademicClassId == filters.ClassId.Value);
                if (filters.SectionId.HasValue)
                    sectionsQuery = sectionsQuery.Where(s => s.Id == filters.SectionId.Value);

                var scopedSections = await sectionsQuery.ToListAsync();
                if (role == "Teacher")
                {
                    scopedSections = scopedSections
                        .Where(sec => teacherSectionPairs.Contains((sec.AcademicClassId, null))
                                      || teacherSectionPairs.Contains((sec.AcademicClassId, sec.Id)))
                        .ToList();
                }

                vm.ClassStrengths = scopedStudents
                    .GroupBy(s => new { s.AcademicClassId, Name = s.AcademicClass?.Name ?? "-", Order = s.AcademicClass?.DisplayOrder ?? 99 })
                    .Select(g => new ClassStrengthRow
                    {
                        ClassName = g.Key.Name,
                        DisplayOrder = g.Key.Order,
                        SectionCount = scopedSections.Count(sec => sec.AcademicClassId == g.Key.AcademicClassId),
                        StudentCount = g.Count()
                    })
                    .OrderBy(r => r.DisplayOrder)
                    .ThenBy(r => r.ClassName)
                    .ToList();

                vm.SectionStrengths = scopedSections
                    .Select(sec => new SectionStrengthRow
                    {
                        ClassName = sec.AcademicClass?.Name ?? "-",
                        SectionName = sec.Name,
                        ClassTeacherName = sec.ClassTeacher?.FullName ?? "Unassigned",
                        StudentCount = scopedStudents.Count(s => s.SectionId == sec.Id)
                    })
                    .OrderBy(r => r.ClassName)
                    .ThenBy(r => r.SectionName)
                    .ToList();
            }

            // 2. Attendance Analytics
            var attendanceQuery = _context.Attendances
                .Include(a => a.Student)
                    .ThenInclude(s => s!.AcademicClass)
                .Where(a => scopedStudentIds.Contains(a.StudentId));

            if (fromDate.HasValue)
                attendanceQuery = attendanceQuery.Where(a => a.AttendanceDate.Date >= fromDate.Value);
            if (toDate.HasValue)
                attendanceQuery = attendanceQuery.Where(a => a.AttendanceDate.Date <= toDate.Value);

            var attendanceList = await attendanceQuery.ToListAsync();
            vm.AttendanceTotalRecords = attendanceList.Count;
            vm.AttendancePresentCount = attendanceList.Count(a => a.Status == "Present");
            vm.AttendanceAbsentCount = attendanceList.Count(a => a.Status == "Absent");
            vm.AttendanceLateCount = attendanceList.Count(a => a.Status == "Late");
            vm.AttendanceRatePercent = vm.AttendanceTotalRecords > 0
                ? Math.Round((decimal)vm.AttendancePresentCount * 100m / vm.AttendanceTotalRecords, 1)
                : 0m;

            vm.AttendanceBreakdown = attendanceList
                .GroupBy(a => role is "Admin" or "Teacher"
                    ? (a.Student?.AcademicClass?.Name ?? "Unassigned")
                    : $"{a.Student?.FirstName} {a.Student?.LastName} ({a.Student?.AcademicClass?.Name ?? "-"})")
                .Select(g => new AttendanceSummaryRow
                {
                    GroupLabel = g.Key,
                    PresentCount = g.Count(x => x.Status == "Present"),
                    AbsentCount = g.Count(x => x.Status == "Absent"),
                    LateCount = g.Count(x => x.Status == "Late")
                })
                .OrderBy(r => r.GroupLabel)
                .ToList();

            // 3. Examination & Subject Performance
            var marksQuery = _context.Marks
                .Include(m => m.ExamSubject)
                    .ThenInclude(es => es!.Exam)
                        .ThenInclude(e => e!.AcademicClass)
                .Include(m => m.ExamSubject)
                    .ThenInclude(es => es!.Subject)
                .Where(m => scopedStudentIds.Contains(m.StudentId) && m.ExamSubject != null && m.ExamSubject.Exam != null);

            if (role is "Student" or "Parent")
                marksQuery = marksQuery.Where(m => m.ExamSubject!.Exam!.AreResultsPublished);
            if (filters.AcademicYearId.HasValue)
                marksQuery = marksQuery.Where(m => m.ExamSubject!.Exam!.AcademicYearId == filters.AcademicYearId.Value);
            if (filters.SubjectId.HasValue)
                marksQuery = marksQuery.Where(m => m.ExamSubject!.SubjectId == filters.SubjectId.Value);
            if (fromDate.HasValue)
                marksQuery = marksQuery.Where(m => m.ExamSubject!.Exam!.StartDate.Date >= fromDate.Value);
            if (toDate.HasValue)
                marksQuery = marksQuery.Where(m => m.ExamSubject!.Exam!.EndDate.Date <= toDate.Value);

            if (role == "Teacher" && teacherId.HasValue)
            {
                var teacherSubIds = await _context.TeacherAssignments
                    .Where(ta => ta.TeacherId == teacherId.Value)
                    .Select(ta => ta.SubjectId)
                    .Union(_context.Timetables.Where(t => t.TeacherId == teacherId.Value).Select(t => t.SubjectId))
                    .Distinct()
                    .ToListAsync();
                marksQuery = marksQuery.Where(m => teacherSubIds.Contains(m.ExamSubject!.SubjectId));
            }

            var marks = await marksQuery
                .Include(m => m.Student)
                .ToListAsync();

            if (role == "Teacher")
            {
                marks = marks
                    .Where(m => m.ExamSubject?.Exam != null && m.Student != null &&
                        teacherSubjectScopes.Any(ts =>
                            ts.ClassId == m.ExamSubject.Exam.AcademicClassId &&
                            ts.SubjectId == m.ExamSubject.SubjectId &&
                            (!ts.SectionId.HasValue || ts.SectionId == m.Student.SectionId)))
                    .ToList();
            }
            vm.ExamMarksCount = marks.Count;
            if (marks.Any())
            {
                var percentages = marks
                    .Where(m => m.ExamSubject!.MaximumMarks > 0)
                    .Select(m => m.ObtainedMarks * 100m / m.ExamSubject!.MaximumMarks)
                    .ToList();
                vm.AverageExamPercent = percentages.Any() ? Math.Round(percentages.Average(), 1) : 0m;

                vm.SubjectPerformance = marks
                    .GroupBy(m => new
                    {
                        SubjectName = m.ExamSubject!.Subject?.Name ?? "-",
                        ClassName = m.ExamSubject.Exam?.AcademicClass?.Name ?? "-"
                    })
                    .Select(g =>
                    {
                        var pctList = g
                            .Where(x => x.ExamSubject!.MaximumMarks > 0)
                            .Select(x => x.ObtainedMarks * 100m / x.ExamSubject!.MaximumMarks)
                            .ToList();
                        var passCount = g.Count(x => x.ObtainedMarks >= x.ExamSubject!.PassingMarks);
                        return new SubjectPerformanceRow
                        {
                            SubjectName = g.Key.SubjectName,
                            ClassName = g.Key.ClassName,
                            EntriesCount = g.Count(),
                            AveragePercent = pctList.Any() ? Math.Round(pctList.Average(), 1) : 0m,
                            HighestPercent = pctList.Any() ? Math.Round(pctList.Max(), 1) : 0m,
                            PassRatePercent = g.Any() ? Math.Round((decimal)passCount * 100m / g.Count(), 1) : 0m
                        };
                    })
                    .OrderBy(r => r.ClassName)
                    .ThenBy(r => r.SubjectName)
                    .ToList();
            }

            // 4. Fee & Payment Summary (Admin, Parent, Student only — Teachers do NOT see financial fee records!)
            if (role is "Admin" or "Parent" or "Student")
            {
                var feeQuery = _context.StudentFees
                    .Include(sf => sf.Student)
                        .ThenInclude(s => s!.AcademicClass)
                    .Include(sf => sf.FeeStructure)
                    .Where(sf => scopedStudentIds.Contains(sf.StudentId));

                if (filters.AcademicYearId.HasValue)
                    feeQuery = feeQuery.Where(sf => sf.FeeStructure != null && sf.FeeStructure.AcademicYearId == filters.AcademicYearId.Value);
                if (fromDate.HasValue)
                    feeQuery = feeQuery.Where(sf => sf.DueDate.Date >= fromDate.Value);
                if (toDate.HasValue)
                    feeQuery = feeQuery.Where(sf => sf.DueDate.Date <= toDate.Value);

                var feeList = await feeQuery.OrderByDescending(sf => sf.DueDate).ToListAsync();
                vm.TotalFeeBilled = feeList.Sum(sf => sf.TotalAmount);
                vm.TotalFeeCollected = feeList.Sum(sf => sf.PaidAmount);
                vm.TotalFeePending = feeList.Sum(sf => sf.BalanceAmount);
                vm.FeeCollectionPercent = vm.TotalFeeBilled > 0
                    ? Math.Round(vm.TotalFeeCollected * 100m / vm.TotalFeeBilled, 1)
                    : 0m;

                vm.FeeSummary = feeList.Select(sf => new FeeReportRow
                {
                    StudentName = sf.Student != null ? $"{sf.Student.FirstName} {sf.Student.LastName}" : "-",
                    AdmissionNumber = sf.Student?.AdmissionNumber ?? "-",
                    ClassName = sf.Student?.AcademicClass?.Name ?? "-",
                    FeeName = sf.FeeStructure?.FeeName ?? "-",
                    TotalAmount = sf.TotalAmount,
                    PaidAmount = sf.PaidAmount,
                    BalanceAmount = sf.BalanceAmount,
                    DueDate = sf.DueDate,
                    Status = sf.Status
                }).ToList();
            }

            // 5. Homework & Assignment Analytics
            var assignQuery = _context.Assignments
                .Include(a => a.AcademicClass)
                .Include(a => a.Section)
                .Include(a => a.Subject)
                .Include(a => a.Teacher)
                .Include(a => a.Submissions)
                .Where(a => a.IsActive);

            if (filters.AcademicYearId.HasValue)
                assignQuery = assignQuery.Where(a => a.AcademicYearId == filters.AcademicYearId.Value);
            if (filters.ClassId.HasValue)
                assignQuery = assignQuery.Where(a => a.AcademicClassId == filters.ClassId.Value);
            if (filters.SectionId.HasValue)
                assignQuery = assignQuery.Where(a => !a.SectionId.HasValue || a.SectionId == filters.SectionId.Value);
            if (filters.SubjectId.HasValue)
                assignQuery = assignQuery.Where(a => a.SubjectId == filters.SubjectId.Value);
            if (fromDate.HasValue)
                assignQuery = assignQuery.Where(a => a.DueDate.Date >= fromDate.Value);
            if (toDate.HasValue)
                assignQuery = assignQuery.Where(a => a.DueDate.Date <= toDate.Value);

            if (role == "Teacher")
                assignQuery = teacherId.HasValue
                    ? assignQuery.Where(a => a.TeacherId == teacherId.Value)
                    : assignQuery.Where(a => false);

            var assignments = await assignQuery.OrderByDescending(a => a.DueDate).ToListAsync();

            if (role is "Student" or "Parent")
            {
                assignments = assignments
                    .Where(a => scopedStudents.Any(st =>
                        st.AcademicClassId == a.AcademicClassId &&
                        (!a.SectionId.HasValue || st.SectionId == a.SectionId) &&
                        (!a.AcademicGroupId.HasValue || st.AcademicGroupId == a.AcademicGroupId)))
                    .ToList();
            }

            vm.TotalAssignments = assignments.Count;
            foreach (var a in assignments)
            {
                var eligible = scopedStudents.Where(st =>
                    st.AcademicClassId == a.AcademicClassId &&
                    (!a.SectionId.HasValue || st.SectionId == a.SectionId) &&
                    (!a.AcademicGroupId.HasValue || st.AcademicGroupId == a.AcademicGroupId)).ToList();

                var scopedSubs = a.Submissions.Where(sub => scopedStudentIds.Contains(sub.StudentId)).ToList();
                var evalSubs = scopedSubs.Where(sub => sub.Status == "Evaluated").ToList();
                vm.TotalSubmissions += scopedSubs.Count;
                vm.EvaluatedSubmissions += evalSubs.Count;

                var firstSub = scopedSubs.FirstOrDefault();
                vm.AssignmentProgress.Add(new AssignmentReportRow
                {
                    AssignmentId = a.Id,
                    Title = a.Title,
                    ClassSection = $"{a.AcademicClass?.Name ?? "-"} ({a.Section?.Name ?? "All"})",
                    SubjectName = a.Subject?.Name ?? "-",
                    TeacherName = a.Teacher?.FullName ?? "-",
                    DueDate = a.DueDate,
                    EligibleCount = eligible.Count,
                    SubmittedCount = scopedSubs.Count,
                    EvaluatedCount = evalSubs.Count,
                    MaxMarks = a.MaxMarks,
                    MarksObtained = firstSub?.MarksObtained,
                    StudentStatus = firstSub == null
                        ? (DateTime.Today > a.DueDate.Date ? "Overdue" : "Pending")
                        : firstSub.Status
                });
            }

            return vm;
        }
    }
}

