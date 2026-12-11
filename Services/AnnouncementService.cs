using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Services
{
    public class AnnouncementService : IAnnouncementService
    {
        private readonly ApplicationDbContext _context;

        public AnnouncementService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Announcement>> GetAllAnnouncementsAsync()
        {
            return await _context.Announcements
                .OrderByDescending(a => a.CreatedAt)
                .ToListAsync();
        }

        public async Task<Announcement?> GetAnnouncementByIdAsync(int id)
        {
            return await _context.Announcements
                .FirstOrDefaultAsync(a => a.Id == id);
        }

        public async Task<bool> CreateAnnouncementAsync(
            Announcement announcement)
        {
            announcement.CreatedAt = DateTime.UtcNow;

            _context.Announcements.Add(announcement);

            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> UpdateAnnouncementAsync(
            Announcement announcement)
        {
            var existing = await _context.Announcements
                .FindAsync(announcement.Id);

            if (existing == null)
                return false;

            _context.Entry(existing)
                .CurrentValues.SetValues(announcement);

            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> DeleteAnnouncementAsync(int id)
        {
            var announcement = await _context.Announcements.FindAsync(id);

            if (announcement == null)
                return false;

            _context.Announcements.Remove(announcement);

            return await _context.SaveChangesAsync() > 0;
        }
    }
}