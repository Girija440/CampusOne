namespace CampusOne.ViewModels
{
    public class ReportFilterViewModel
    {
        public int? AcademicYearId { get; set; }
        public int? ClassId { get; set; }
        public int? SectionId { get; set; }
        public int? SubjectId { get; set; }
        public int? StudentId { get; set; }
        public DateTime? DateFrom { get; set; }
        public DateTime? DateTo { get; set; }
        public string ActiveTab { get; set; } = "overview";
    }

    public class ReportDashboardViewModel
    {
        public string RoleScope { get; set; } = "Admin";
        public string ScopeDescription { get; set; } = string.Empty;
        public ReportFilterViewModel Filters { get; set; } = new();

        // Real DB KPI Totals
        public int TotalStudents { get; set; }
        public int TotalTeachers { get; set; }
        public int TotalParents { get; set; }
        public int TotalClasses { get; set; }

        public int AttendanceTotalRecords { get; set; }
        public int AttendancePresentCount { get; set; }
        public int AttendanceAbsentCount { get; set; }
        public int AttendanceLateCount { get; set; }
        public decimal AttendanceRatePercent { get; set; }

        public int ExamMarksCount { get; set; }
        public decimal AverageExamPercent { get; set; }

        public decimal TotalFeeBilled { get; set; }
        public decimal TotalFeeCollected { get; set; }
        public decimal TotalFeePending { get; set; }
        public decimal FeeCollectionPercent { get; set; }

        public int TotalAssignments { get; set; }
        public int TotalSubmissions { get; set; }
        public int EvaluatedSubmissions { get; set; }

        public List<ClassStrengthRow> ClassStrengths { get; set; } = new();
        public List<SectionStrengthRow> SectionStrengths { get; set; } = new();
        public List<AttendanceSummaryRow> AttendanceBreakdown { get; set; } = new();
        public List<SubjectPerformanceRow> SubjectPerformance { get; set; } = new();
        public List<FeeReportRow> FeeSummary { get; set; } = new();
        public List<AssignmentReportRow> AssignmentProgress { get; set; } = new();
    }

    public class ClassStrengthRow
    {
        public string ClassName { get; set; } = "-";
        public int DisplayOrder { get; set; }
        public int SectionCount { get; set; }
        public int StudentCount { get; set; }
    }

    public class SectionStrengthRow
    {
        public string ClassName { get; set; } = "-";
        public string SectionName { get; set; } = "-";
        public string ClassTeacherName { get; set; } = "Unassigned";
        public int StudentCount { get; set; }
    }

    public class AttendanceSummaryRow
    {
        public string GroupLabel { get; set; } = "-";
        public int PresentCount { get; set; }
        public int AbsentCount { get; set; }
        public int LateCount { get; set; }
        public int TotalCount => PresentCount + AbsentCount + LateCount;
        public decimal PresentPercent => TotalCount > 0 ? Math.Round((decimal)PresentCount * 100m / TotalCount, 1) : 0m;
    }

    public class SubjectPerformanceRow
    {
        public string SubjectName { get; set; } = "-";
        public string ClassName { get; set; } = "-";
        public int EntriesCount { get; set; }
        public decimal AveragePercent { get; set; }
        public decimal HighestPercent { get; set; }
        public decimal PassRatePercent { get; set; }
    }

    public class FeeReportRow
    {
        public string StudentName { get; set; } = "-";
        public string AdmissionNumber { get; set; } = "-";
        public string ClassName { get; set; } = "-";
        public string FeeName { get; set; } = "-";
        public decimal TotalAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal BalanceAmount { get; set; }
        public DateTime DueDate { get; set; }
        public string Status { get; set; } = "Pending";
    }

    public class AssignmentReportRow
    {
        public int AssignmentId { get; set; }
        public string Title { get; set; } = "-";
        public string ClassSection { get; set; } = "-";
        public string SubjectName { get; set; } = "-";
        public string TeacherName { get; set; } = "-";
        public DateTime DueDate { get; set; }
        public int EligibleCount { get; set; }
        public int SubmittedCount { get; set; }
        public int EvaluatedCount { get; set; }
        public decimal CompletionPercent => EligibleCount > 0 ? Math.Round((decimal)SubmittedCount * 100m / EligibleCount, 1) : 0m;
        public string? StudentStatus { get; set; }
        public decimal? MarksObtained { get; set; }
        public decimal MaxMarks { get; set; }
    }
}

