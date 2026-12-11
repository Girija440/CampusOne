using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Services
{
    public class TeacherService : ITeacherService
    {
        private readonly ApplicationDbContext _context;

        public TeacherService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Teacher>> GetAllTeachersAsync()
        {
            return await _context.Teachers
                .OrderBy(t => t.FullName)
                .ToListAsync();
        }

        public async Task<Teacher?> GetTeacherByIdAsync(int id)
        {
            return await _context.Teachers
                .FirstOrDefaultAsync(t => t.Id == id);
        }

        public async Task<bool> CreateTeacherAsync(Teacher teacher)
        {
            _context.Teachers.Add(teacher);

            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> UpdateTeacherAsync(Teacher teacher)
        {
            var existingTeacher = await _context.Teachers
                .FindAsync(teacher.Id);

            if (existingTeacher == null)
                return false;

            _context.Entry(existingTeacher)
                .CurrentValues.SetValues(teacher);

            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> DeleteTeacherAsync(int id)
        {
            var teacher = await _context.Teachers.FindAsync(id);

            if (teacher == null)
                return false;

            teacher.IsActive = false;

            return await _context.SaveChangesAsync() > 0;
        }
    }
}