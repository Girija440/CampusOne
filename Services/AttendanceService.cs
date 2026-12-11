using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Services
{
    public class AttendanceService : IAttendanceService
    {
        private readonly ApplicationDbContext _context;

        public AttendanceService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Attendance>> GetAllAttendanceAsync()
        {
            return await _context.Attendances
                .Include(a => a.Student)
                .OrderByDescending(a => a.AttendanceDate)
                .ToListAsync();
        }

        public async Task<IEnumerable<Attendance>> GetAttendanceByStudentAsync(
            int studentId)
        {
            return await _context.Attendances
                .Where(a => a.StudentId == studentId)
                .OrderByDescending(a => a.AttendanceDate)
                .ToListAsync();
        }

        public async Task<bool> MarkAttendanceAsync(Attendance attendance)
        {
            _context.Attendances.Add(attendance);

            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> UpdateAttendanceAsync(Attendance attendance)
        {
            var existing = await _context.Attendances
                .FindAsync(attendance.Id);

            if (existing == null)
                return false;

            _context.Entry(existing)
                .CurrentValues.SetValues(attendance);

            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> DeleteAttendanceAsync(int id)
        {
            var attendance = await _context.Attendances.FindAsync(id);

            if (attendance == null)
                return false;

            _context.Attendances.Remove(attendance);

            return await _context.SaveChangesAsync() > 0;
        }
    }
}