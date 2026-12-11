using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Services
{
    public class AssignmentService : IAssignmentService
    {
        private readonly ApplicationDbContext _context;

        public AssignmentService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Assignment>> GetAllAssignmentsAsync()
        {
            return await _context.Assignments
                .Include(a => a.AcademicYear)
                .Include(a => a.AcademicClass)
                .Include(a => a.AcademicGroup)
                .Include(a => a.Section)
                .Include(a => a.Subject)
                .Include(a => a.Teacher)
                .Include(a => a.Submissions)
                    .ThenInclude(s => s.Student)
                .OrderByDescending(a => a.DueDate)
                .ThenByDescending(a => a.CreatedAt)
                .ToListAsync();
        }

        public async Task<Assignment?> GetAssignmentByIdAsync(int id)
        {
            return await _context.Assignments
                .Include(a => a.AcademicYear)
                .Include(a => a.AcademicClass)
                .Include(a => a.AcademicGroup)
                .Include(a => a.Section)
                .Include(a => a.Subject)
                .Include(a => a.Teacher)
                .Include(a => a.Submissions)
                    .ThenInclude(s => s.Student)
                        .ThenInclude(st => st!.Section)
                .FirstOrDefaultAsync(a => a.Id == id);
        }

        public async Task<AssignmentSubmission?> GetSubmissionByIdAsync(int submissionId)
        {
            return await _context.AssignmentSubmissions
                .Include(s => s.Assignment)
                    .ThenInclude(a => a!.Subject)
                .Include(s => s.Assignment)
                    .ThenInclude(a => a!.Teacher)
                .Include(s => s.Student)
                    .ThenInclude(st => st!.StudentParents)
                        .ThenInclude(sp => sp.Parent)
                .FirstOrDefaultAsync(s => s.Id == submissionId);
        }

        public async Task<bool> CreateAssignmentAsync(Assignment assignment)
        {
            assignment.CreatedAt = DateTime.UtcNow;
            _context.Assignments.Add(assignment);
            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> UpdateAssignmentAsync(Assignment assignment)
        {
            var existing = await _context.Assignments.FindAsync(assignment.Id);
            if (existing == null) return false;

            existing.AcademicYearId = assignment.AcademicYearId;
            existing.AcademicClassId = assignment.AcademicClassId;
            existing.AcademicGroupId = assignment.AcademicGroupId;
            existing.SectionId = assignment.SectionId;
            existing.SubjectId = assignment.SubjectId;
            existing.TeacherId = assignment.TeacherId;
            existing.Title = assignment.Title;
            existing.Instructions = assignment.Instructions;
            existing.AssignedDate = assignment.AssignedDate;
            existing.DueDate = assignment.DueDate;
            existing.MaxMarks = assignment.MaxMarks;
            existing.AllowSubmissions = assignment.AllowSubmissions;
            existing.IsActive = assignment.IsActive;

            if (!string.IsNullOrWhiteSpace(assignment.AttachmentStoredPath))
            {
                existing.AttachmentStoredPath = assignment.AttachmentStoredPath;
                existing.AttachmentFileName = assignment.AttachmentFileName;
            }

            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> SetAssignmentActiveAsync(int id, bool isActive)
        {
            var existing = await _context.Assignments.FindAsync(id);
            if (existing == null) return false;

            existing.IsActive = isActive;
            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<(bool Success, string? ErrorMessage)> CreateSubmissionAsync(AssignmentSubmission submission)
        {
            var assignment = await _context.Assignments.FirstOrDefaultAsync(a => a.Id == submission.AssignmentId);
            if (assignment == null || !assignment.IsActive)
            {
                return (false, "This assignment is no longer active.");
            }

            if (!assignment.AllowSubmissions)
            {
                return (false, "Submissions are disabled for this assignment.");
            }

            if (DateTime.Today > assignment.DueDate.Date)
            {
                return (false, $"The submission deadline ({assignment.DueDate:dd MMM yyyy}) has passed.");
            }

            var alreadyExists = await _context.AssignmentSubmissions
                .AnyAsync(s => s.AssignmentId == submission.AssignmentId && s.StudentId == submission.StudentId);
            if (alreadyExists)
            {
                return (false, "Duplicate submission blocked: you have already submitted this assignment.");
            }

            submission.Status = "Submitted";
            submission.SubmittedAt = DateTime.UtcNow;
            _context.AssignmentSubmissions.Add(submission);

            try
            {
                await _context.SaveChangesAsync();
                return (true, null);
            }
            catch (DbUpdateException)
            {
                return (false, "Duplicate submission blocked: you have already submitted this assignment.");
            }
        }

        public async Task<(bool Success, string? ErrorMessage)> EvaluateSubmissionAsync(
            int submissionId,
            decimal marksObtained,
            string? feedback,
            string evaluatorUserId)
        {
            var submission = await _context.AssignmentSubmissions
                .Include(s => s.Assignment)
                .FirstOrDefaultAsync(s => s.Id == submissionId);

            if (submission == null || submission.Assignment == null)
            {
                return (false, "Submission not found.");
            }

            if (marksObtained < 0 || marksObtained > submission.Assignment.MaxMarks)
            {
                return (false, $"Marks must be between 0 and {submission.Assignment.MaxMarks:0.##}.");
            }

            submission.MarksObtained = Math.Round(marksObtained, 2);
            submission.TeacherFeedback = string.IsNullOrWhiteSpace(feedback) ? null : feedback.Trim();
            submission.Status = "Evaluated";
            submission.EvaluatedByUserId = evaluatorUserId;
            submission.EvaluatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();
            return (true, null);
        }
    }
}

