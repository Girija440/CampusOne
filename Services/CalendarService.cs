using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Services
{
    public class CalendarService : ICalendarService
    {
        private readonly ApplicationDbContext _context;

        public CalendarService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<AcademicEvent>> GetAllEventsAsync()
        {
            return await _context.AcademicEvents
                .Include(e => e.AcademicYear)
                .Include(e => e.AcademicClass)
                .OrderBy(e => e.StartDate)
                .ThenBy(e => e.Title)
                .ToListAsync();
        }

        public async Task<AcademicEvent?> GetEventByIdAsync(int id)
        {
            return await _context.AcademicEvents
                .Include(e => e.AcademicYear)
                .Include(e => e.AcademicClass)
                .FirstOrDefaultAsync(e => e.Id == id);
        }

        public async Task<bool> CreateEventAsync(AcademicEvent academicEvent)
        {
            academicEvent.CreatedAt = DateTime.UtcNow;
            _context.AcademicEvents.Add(academicEvent);
            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> UpdateEventAsync(AcademicEvent academicEvent)
        {
            var existing = await _context.AcademicEvents.FindAsync(academicEvent.Id);
            if (existing == null) return false;

            existing.Title = academicEvent.Title;
            existing.Description = academicEvent.Description;
            existing.Category = academicEvent.Category;
            existing.StartDate = academicEvent.StartDate;
            existing.EndDate = academicEvent.EndDate;
            existing.IsAllDay = academicEvent.IsAllDay;
            existing.Location = academicEvent.Location;
            existing.TargetRole = academicEvent.TargetRole;
            existing.AcademicYearId = academicEvent.AcademicYearId;
            existing.AcademicClassId = academicEvent.AcademicClassId;
            existing.IsActive = academicEvent.IsActive;

            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> SetEventActiveAsync(int id, bool isActive)
        {
            var existing = await _context.AcademicEvents.FindAsync(id);
            if (existing == null) return false;
            existing.IsActive = isActive;
            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> DeleteEventAsync(int id)
        {
            var existing = await _context.AcademicEvents.FindAsync(id);
            if (existing == null) return false;
            _context.AcademicEvents.Remove(existing);
            return await _context.SaveChangesAsync() > 0;
        }
    }
}

