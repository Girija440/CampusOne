using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Services
{
    public class ExamService : IExamService
    {
        private readonly ApplicationDbContext _context;

        public ExamService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Exam>> GetAllExamsAsync()
        {
            return await _context.Exams
                .Include(e => e.AcademicYear)
                .Include(e => e.AcademicClass)
                .Include(e => e.AcademicGroup)
                .Include(e => e.Section)
                .Include(e => e.ExamSubjects)
                    .ThenInclude(es => es.Subject)
                .OrderByDescending(e => e.StartDate)
                .ToListAsync();
        }

        public async Task<Exam?> GetExamByIdAsync(int id)
        {
            return await _context.Exams
                .Include(e => e.AcademicYear)
                .Include(e => e.AcademicClass)
                .Include(e => e.AcademicGroup)
                .Include(e => e.Section)
                .Include(e => e.ExamSubjects)
                    .ThenInclude(es => es.Subject)
                .FirstOrDefaultAsync(e => e.Id == id);
        }

        public async Task<bool> CreateExamAsync(Exam exam)
        {
            _context.Exams.Add(exam);

            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> UpdateExamAsync(Exam exam)
        {
            var existing = await _context.Exams.FindAsync(exam.Id);

            if (existing == null)
                return false;

            _context.Entry(existing).CurrentValues.SetValues(exam);

            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<IEnumerable<Mark>> GetStudentMarksAsync(int studentId)
        {
            return await _context.Marks
                .Include(m => m.ExamSubject)
                    .ThenInclude(es => es!.Exam)
                .Include(m => m.ExamSubject)
                    .ThenInclude(es => es!.Subject)
                .Where(m => m.StudentId == studentId)
                .ToListAsync();
        }

        public async Task<bool> SaveMarkAsync(Mark mark)
        {
            var existing = await _context.Marks.FirstOrDefaultAsync(m =>
                m.StudentId == mark.StudentId &&
                m.ExamSubjectId == mark.ExamSubjectId);

            if (existing == null)
            {
                _context.Marks.Add(mark);
            }
            else
            {
                existing.ObtainedMarks = mark.ObtainedMarks;
                existing.Grade = mark.Grade;
                existing.Remarks = mark.Remarks;
                existing.UpdatedAt = DateTime.UtcNow;
            }

            return await _context.SaveChangesAsync() > 0;
        }
    }
}