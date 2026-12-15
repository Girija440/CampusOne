
using CampusOne.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Data
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public ApplicationDbContext(
            DbContextOptions<ApplicationDbContext> options)
            : base(options)
        {
        }

        protected ApplicationDbContext(DbContextOptions options)
            : base(options)
        {
        }

        // =====================================
        // ACADEMIC MANAGEMENT
        // =====================================

        public DbSet<AcademicYear> AcademicYears { get; set; }
        public DbSet<AcademicClass> AcademicClasses { get; set; }
        public DbSet<Section> Sections { get; set; }
        public DbSet<Subject> Subjects { get; set; }
        public DbSet<AcademicGroup> AcademicGroups { get; set; }
        public DbSet<AcademicGroupSubject> AcademicGroupSubjects { get; set; }

        // =====================================
        // ADMISSION MANAGEMENT
        // =====================================

        public DbSet<Admission> Admissions { get; set; }
        public DbSet<AdmissionDocument> AdmissionDocuments { get; set; }
        public DbSet<AdmissionSequence> AdmissionSequences { get; set; }

        // =====================================
        // STUDENT AND PARENT MANAGEMENT
        // =====================================

        public DbSet<Student> Students { get; set; }
        public DbSet<Parent> Parents { get; set; }
        public DbSet<StudentParent> StudentParents { get; set; }

        // =====================================
        // TEACHER MANAGEMENT
        // =====================================

        public DbSet<Teacher> Teachers { get; set; }
        public DbSet<TeacherAssignment> TeacherAssignments { get; set; }

        // =====================================
        // ATTENDANCE AND TIMETABLE
        // =====================================

        public DbSet<Attendance> Attendances { get; set; }
        public DbSet<Timetable> Timetables { get; set; }
        public DbSet<Assignment> Assignments { get; set; }
        public DbSet<AssignmentSubmission> AssignmentSubmissions { get; set; }

        // =====================================
        // EXAMINATION AND RESULTS
        // =====================================

        public DbSet<Exam> Exams { get; set; }
        public DbSet<ExamSubject> ExamSubjects { get; set; }
        public DbSet<Mark> Marks { get; set; }

        // =====================================
        // FEE AND PAYMENT MANAGEMENT
        // =====================================

        public DbSet<FeeStructure> FeeStructures { get; set; }
        public DbSet<StudentFee> StudentFees { get; set; }
        public DbSet<Payment> Payments { get; set; }
        public DbSet<PaymentSequence> PaymentSequences { get; set; }

        // =====================================
        // COMMUNICATION & CALENDAR
        // =====================================

        public DbSet<Announcement> Announcements { get; set; }
        public DbSet<Notification> Notifications { get; set; }
        public DbSet<LeaveRequest> LeaveRequests { get; set; }
        public DbSet<AcademicEvent> AcademicEvents { get; set; }

        // =====================================
        // ADMIN-ASSISTED PASSWORD RESET
        // =====================================

        public DbSet<PasswordResetRequest> PasswordResetRequests { get; set; }
        public DbSet<PasswordResetCode> PasswordResetCodes { get; set; }
        public DbSet<PasswordResetAuditLog> PasswordResetAuditLogs { get; set; }

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            var isNpgsql = Database.IsNpgsql();

            // =====================================
            // PRIMARY KEYS AND UNIQUE INDEXES
            // =====================================

            builder.Entity<StudentParent>()
                .HasKey(sp => new { sp.StudentId, sp.ParentId });

            builder.Entity<AcademicGroupSubject>()
                .HasKey(ags => new { ags.AcademicGroupId, ags.SubjectId });

            builder.Entity<Section>()
                .HasIndex(s => new { s.AcademicClassId, s.AcademicGroupId, s.Name })
                .IsUnique()
                .HasFilter(null);

            builder.Entity<Subject>()
                .HasIndex(s => new { s.AcademicClassId, s.Name })
                .IsUnique();

            builder.Entity<Student>()
                .HasIndex(s => s.AdmissionId)
                .IsUnique()
                .HasFilter(isNpgsql ? "\"AdmissionId\" IS NOT NULL" : "[AdmissionId] IS NOT NULL");

            builder.Entity<Student>()
                .HasIndex(s => s.AdmissionNumber)
                .IsUnique();

            builder.Entity<Admission>()
                .HasIndex(a => a.ApplicationNumber)
                .IsUnique();

            builder.Entity<Mark>()
                .HasIndex(m => new { m.StudentId, m.ExamSubjectId })
                .IsUnique();

            builder.Entity<StudentFee>()
                .HasIndex(sf => new { sf.StudentId, sf.FeeStructureId })
                .IsUnique();

            builder.Entity<AssignmentSubmission>()
                .HasIndex(s => new { s.AssignmentId, s.StudentId })
                .IsUnique();

            builder.Entity<Payment>()
                .HasIndex(p => p.ReceiptNumber)
                .IsUnique()
                .HasFilter(isNpgsql ? "\"ReceiptNumber\" IS NOT NULL" : "[ReceiptNumber] IS NOT NULL");

            builder.Entity<Notification>()
                .HasIndex(n => new { n.UserId, n.IsRead, n.CreatedAt });

            builder.Entity<AcademicEvent>()
                .HasIndex(e => new { e.StartDate, e.EndDate });

            // =====================================
            // DECIMAL PRECISION CONFIGURATION
            // =====================================

            // Examination marks
            builder.Entity<ExamSubject>()
                .Property(e => e.MaximumMarks)
                .HasPrecision(6, 2);

            builder.Entity<ExamSubject>()
                .Property(e => e.PassingMarks)
                .HasPrecision(6, 2);

            builder.Entity<Mark>()
                .Property(m => m.ObtainedMarks)
                .HasPrecision(6, 2);

            // Fee structure
            builder.Entity<FeeStructure>()
                .Property(f => f.Amount)
                .HasPrecision(18, 2);

            // Student fees
            builder.Entity<StudentFee>()
                .Property(f => f.TotalAmount)
                .HasPrecision(18, 2);

            builder.Entity<StudentFee>()
                .Property(f => f.PaidAmount)
                .HasPrecision(18, 2);

            builder.Entity<StudentFee>()
                .Property(f => f.BalanceAmount)
                .HasPrecision(18, 2);

            // Payments
            builder.Entity<Payment>()
                .Property(p => p.Amount)
                .HasPrecision(18, 2);

            // Homework & Assignments
            builder.Entity<Assignment>()
                .Property(a => a.MaxMarks)
                .HasPrecision(6, 2);

            builder.Entity<AssignmentSubmission>()
                .Property(s => s.MarksObtained)
                .HasPrecision(6, 2);

            // =====================================
            // ACADEMIC MANAGEMENT RELATIONSHIPS
            // =====================================

            builder.Entity<AcademicClass>()
                .HasOne(ac => ac.AcademicYear)
                .WithMany(ay => ay.AcademicClasses)
                .HasForeignKey(ac => ac.AcademicYearId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Section>()
                .HasOne(s => s.AcademicClass)
                .WithMany(ac => ac.Sections)
                .HasForeignKey(s => s.AcademicClassId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Section>()
                .HasOne(s => s.AcademicGroup)
                .WithMany(ag => ag.Sections)
                .HasForeignKey(s => s.AcademicGroupId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Section>()
                .HasOne(s => s.ClassTeacher)
                .WithMany(t => t.ClassTeacherSections)
                .HasForeignKey(s => s.ClassTeacherId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Subject>()
                .HasOne(s => s.AcademicClass)
                .WithMany(ac => ac.Subjects)
                .HasForeignKey(s => s.AcademicClassId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<AcademicGroup>()
                .HasOne(ag => ag.AcademicYear)
                .WithMany()
                .HasForeignKey(ag => ag.AcademicYearId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<AcademicGroup>()
                .HasOne(ag => ag.AcademicClass)
                .WithMany(ac => ac.AcademicGroups)
                .HasForeignKey(ag => ag.AcademicClassId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<AcademicGroupSubject>()
                .HasOne(ags => ags.AcademicGroup)
                .WithMany(ag => ag.GroupSubjects)
                .HasForeignKey(ags => ags.AcademicGroupId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<AcademicGroupSubject>()
                .HasOne(ags => ags.Subject)
                .WithMany(s => s.AcademicGroupSubjects)
                .HasForeignKey(ags => ags.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================
            // ADMISSION RELATIONSHIPS
            // =====================================

            builder.Entity<Admission>()
                .HasOne(a => a.AcademicYear)
                .WithMany()
                .HasForeignKey(a => a.AcademicYearId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Admission>()
                .HasOne(a => a.AcademicClass)
                .WithMany()
                .HasForeignKey(a => a.AcademicClassId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<AdmissionDocument>()
                .HasOne(ad => ad.Admission)
                .WithMany(a => a.Documents)
                .HasForeignKey(ad => ad.AdmissionId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================
            // STUDENT AND PARENT RELATIONSHIPS
            // =====================================

            builder.Entity<Student>()
                .HasOne(s => s.Admission)
                .WithOne()
                .HasForeignKey<Student>(s => s.AdmissionId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Student>()
                .HasOne(s => s.AcademicClass)
                .WithMany(ac => ac.Students)
                .HasForeignKey(s => s.AcademicClassId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Student>()
                .HasOne(s => s.Section)
                .WithMany(sec => sec.Students)
                .HasForeignKey(s => s.SectionId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Student>()
                .HasOne(s => s.AcademicGroup)
                .WithMany(ag => ag.Students)
                .HasForeignKey(s => s.AcademicGroupId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<StudentParent>()
                .HasOne(sp => sp.Student)
                .WithMany(s => s.StudentParents)
                .HasForeignKey(sp => sp.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<StudentParent>()
                .HasOne(sp => sp.Parent)
                .WithMany(p => p.StudentParents)
                .HasForeignKey(sp => sp.ParentId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================
            // ATTENDANCE RELATIONSHIP
            // =====================================

            builder.Entity<Attendance>()
                .HasOne(a => a.Student)
                .WithMany(s => s.Attendances)
                .HasForeignKey(a => a.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================
            // TIMETABLE RELATIONSHIPS
            // =====================================

            builder.Entity<Timetable>()
                .HasOne(t => t.AcademicYear)
                .WithMany()
                .HasForeignKey(t => t.AcademicYearId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Timetable>()
                .HasOne(t => t.AcademicClass)
                .WithMany()
                .HasForeignKey(t => t.AcademicClassId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Timetable>()
                .HasOne(t => t.Section)
                .WithMany()
                .HasForeignKey(t => t.SectionId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Timetable>()
                .HasOne(t => t.Subject)
                .WithMany()
                .HasForeignKey(t => t.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Timetable>()
                .HasOne(t => t.Teacher)
                .WithMany()
                .HasForeignKey(t => t.TeacherId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Timetable>()
                .HasOne(t => t.AcademicGroup)
                .WithMany()
                .HasForeignKey(t => t.AcademicGroupId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================
            // EXAM AND MARK RELATIONSHIPS
            // =====================================

            builder.Entity<Exam>()
                .HasOne(e => e.AcademicYear)
                .WithMany()
                .HasForeignKey(e => e.AcademicYearId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Exam>()
                .HasOne(e => e.AcademicClass)
                .WithMany()
                .HasForeignKey(e => e.AcademicClassId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Exam>()
                .HasOne(e => e.AcademicGroup)
                .WithMany()
                .HasForeignKey(e => e.AcademicGroupId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Exam>()
                .HasOne(e => e.Section)
                .WithMany()
                .HasForeignKey(e => e.SectionId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ExamSubject>()
                .HasOne(es => es.Exam)
                .WithMany(e => e.ExamSubjects)
                .HasForeignKey(es => es.ExamId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<ExamSubject>()
                .HasOne(es => es.Subject)
                .WithMany()
                .HasForeignKey(es => es.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Mark>()
                .HasOne(m => m.Student)
                .WithMany()
                .HasForeignKey(m => m.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Mark>()
                .HasOne(m => m.ExamSubject)
                .WithMany()
                .HasForeignKey(m => m.ExamSubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================
            // FEE AND PAYMENT RELATIONSHIPS
            // =====================================

            builder.Entity<FeeStructure>()
                .HasOne(fs => fs.AcademicYear)
                .WithMany()
                .HasForeignKey(fs => fs.AcademicYearId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<FeeStructure>()
                .HasOne(fs => fs.AcademicClass)
                .WithMany()
                .HasForeignKey(fs => fs.AcademicClassId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<StudentFee>()
                .HasOne(sf => sf.Student)
                .WithMany()
                .HasForeignKey(sf => sf.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<StudentFee>()
                .HasOne(sf => sf.FeeStructure)
                .WithMany()
                .HasForeignKey(sf => sf.FeeStructureId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Payment>()
                .HasOne(p => p.StudentFee)
                .WithMany(sf => sf.Payments)
                .HasForeignKey(p => p.StudentFeeId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================
            // TEACHER ASSIGNMENTS
            // =====================================

            builder.Entity<TeacherAssignment>()
                .HasOne(ta => ta.Teacher)
                .WithMany()
                .HasForeignKey(ta => ta.TeacherId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<TeacherAssignment>()
                .HasOne(ta => ta.AcademicYear)
                .WithMany()
                .HasForeignKey(ta => ta.AcademicYearId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<TeacherAssignment>()
                .HasOne(ta => ta.AcademicClass)
                .WithMany()
                .HasForeignKey(ta => ta.AcademicClassId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<TeacherAssignment>()
                .HasOne(ta => ta.Section)
                .WithMany()
                .HasForeignKey(ta => ta.SectionId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<TeacherAssignment>()
                .HasOne(ta => ta.Subject)
                .WithMany()
                .HasForeignKey(ta => ta.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<TeacherAssignment>()
                .HasOne(ta => ta.AcademicGroup)
                .WithMany()
                .HasForeignKey(ta => ta.AcademicGroupId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================
            // HOMEWORK & ASSIGNMENT RELATIONSHIPS
            // =====================================

            builder.Entity<Assignment>()
                .HasOne(a => a.AcademicYear)
                .WithMany()
                .HasForeignKey(a => a.AcademicYearId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Assignment>()
                .HasOne(a => a.AcademicClass)
                .WithMany()
                .HasForeignKey(a => a.AcademicClassId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Assignment>()
                .HasOne(a => a.Section)
                .WithMany()
                .HasForeignKey(a => a.SectionId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Assignment>()
                .HasOne(a => a.AcademicGroup)
                .WithMany()
                .HasForeignKey(a => a.AcademicGroupId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Assignment>()
                .HasOne(a => a.Subject)
                .WithMany()
                .HasForeignKey(a => a.SubjectId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<Assignment>()
                .HasOne(a => a.Teacher)
                .WithMany()
                .HasForeignKey(a => a.TeacherId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<AssignmentSubmission>()
                .HasOne(s => s.Assignment)
                .WithMany(a => a.Submissions)
                .HasForeignKey(s => s.AssignmentId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<AssignmentSubmission>()
                .HasOne(s => s.Student)
                .WithMany()
                .HasForeignKey(s => s.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================
            // ACADEMIC CALENDAR RELATIONSHIPS
            // =====================================

            builder.Entity<AcademicEvent>()
                .HasOne(e => e.AcademicYear)
                .WithMany()
                .HasForeignKey(e => e.AcademicYearId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<AcademicEvent>()
                .HasOne(e => e.AcademicClass)
                .WithMany()
                .HasForeignKey(e => e.AcademicClassId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            // =====================================
            // ADMIN-ASSISTED PASSWORD RESET
            // =====================================

            builder.Entity<PasswordResetRequest>()
                .HasIndex(r => new { r.TargetUserId, r.Status });

            builder.Entity<PasswordResetRequest>()
                .HasIndex(r => new { r.Status, r.RequestedAtUtc });

            builder.Entity<PasswordResetRequest>()
                .HasOne(r => r.TargetUser)
                .WithMany()
                .HasForeignKey(r => r.TargetUserId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<PasswordResetRequest>()
                .HasOne(r => r.ReviewedByAdmin)
                .WithMany()
                .HasForeignKey(r => r.ReviewedByAdminId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<PasswordResetCode>()
                .HasIndex(c => new { c.TargetUserId, c.IsUsed, c.IsRevoked, c.ExpiresAtUtc });

            builder.Entity<PasswordResetCode>()
                .HasOne(c => c.TargetUser)
                .WithMany()
                .HasForeignKey(c => c.TargetUserId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<PasswordResetCode>()
                .HasOne(c => c.IssuedByAdmin)
                .WithMany()
                .HasForeignKey(c => c.IssuedByAdminId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<PasswordResetCode>()
                .HasOne(c => c.Request)
                .WithMany(r => r.ResetCodes)
                .HasForeignKey(c => c.RequestId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<PasswordResetAuditLog>()
                .HasIndex(a => a.OccurredAtUtc);

            builder.Entity<PasswordResetAuditLog>()
                .HasIndex(a => new { a.TargetUserId, a.OccurredAtUtc });

            builder.Entity<PasswordResetAuditLog>()
                .HasOne(a => a.TargetUser)
                .WithMany()
                .HasForeignKey(a => a.TargetUserId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<PasswordResetAuditLog>()
                .HasOne(a => a.AdminUser)
                .WithMany()
                .HasForeignKey(a => a.AdminUserId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Entity<PasswordResetAuditLog>()
                .HasOne(a => a.ResetCode)
                .WithMany()
                .HasForeignKey(a => a.ResetCodeId)
                .IsRequired(false)
                .OnDelete(DeleteBehavior.Restrict);

            if (isNpgsql)
            {
                // Preserve wall-clock DateTime behavior (DateTime.Today / Unspecified form dates / UtcNow) on PostgreSQL
                foreach (var entityType in builder.Model.GetEntityTypes())
                {
                    foreach (var property in entityType.GetProperties())
                    {
                        if (property.ClrType == typeof(DateTime) || property.ClrType == typeof(DateTime?))
                        {
                            property.SetColumnType("timestamp without time zone");
                        }
                    }
                }
            }
        }
    }
}
