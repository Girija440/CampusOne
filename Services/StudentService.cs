using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Services
{
    public class StudentService : IStudentService
    {
        private readonly ApplicationDbContext _context;

        public StudentService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Student>> GetAllStudentsAsync()
        {
            return await _context.Students
                .Include(s => s.AcademicClass)
                .Include(s => s.AcademicGroup)
                .Include(s => s.Section)
                    .ThenInclude(sec => sec!.ClassTeacher)
                .Include(s => s.StudentParents)
                    .ThenInclude(sp => sp.Parent)
                .OrderBy(s => s.AcademicClass!.DisplayOrder == 0 ? int.MaxValue : s.AcademicClass.DisplayOrder)
                .ThenBy(s => s.AcademicClass!.Name)
                .ThenBy(s => s.Section!.Name)
                .ThenBy(s => s.FirstName)
                .ThenBy(s => s.LastName)
                .ToListAsync();
        }

        public async Task<Student?> GetStudentByIdAsync(int id)
        {
            return await _context.Students
                .Include(s => s.AcademicClass)
                .Include(s => s.AcademicGroup)
                .Include(s => s.Section)
                    .ThenInclude(sec => sec!.ClassTeacher)
                .Include(s => s.StudentParents)
                    .ThenInclude(sp => sp.Parent)
                .FirstOrDefaultAsync(s => s.Id == id);
        }

        public async Task<bool> CreateStudentAsync(Student student)
        {
            _context.Students.Add(student);

            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> UpdateStudentAsync(Student student)
        {
            var existingStudent = await _context.Students
                .FindAsync(student.Id);

            if (existingStudent == null)
                return false;

            _context.Entry(existingStudent)
                .CurrentValues.SetValues(student);

            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> DeleteStudentAsync(int id)
        {
            var student = await _context.Students.FindAsync(id);

            if (student == null)
                return false;

            student.IsActive = false;

            return await _context.SaveChangesAsync() > 0;
        }
    }
}