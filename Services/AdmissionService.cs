using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Services
{
    public class AdmissionService : IAdmissionService
    {
        private readonly ApplicationDbContext _context;

        public AdmissionService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Admission>> GetAllAdmissionsAsync()
        {
            return await _context.Admissions
                .Include(a => a.Documents)
                .OrderByDescending(a => a.SubmittedAt)
                .ToListAsync();
        }

        public async Task<Admission?> GetAdmissionByIdAsync(int id)
        {
            return await _context.Admissions
                .Include(a => a.Documents)
                .FirstOrDefaultAsync(a => a.Id == id);
        }

        public async Task<Admission?> GetAdmissionByApplicationNumberAsync(
            string applicationNumber)
        {
            return await _context.Admissions
                .Include(a => a.Documents)
                .FirstOrDefaultAsync(
                    a => a.ApplicationNumber == applicationNumber);
        }

        public async Task<bool> CreateAdmissionAsync(Admission admission)
        {
            admission.SubmittedAt = DateTime.UtcNow;

            _context.Admissions.Add(admission);

            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> UpdateAdmissionStatusAsync(
            int id, string status)
        {
            var admission = await _context.Admissions.FindAsync(id);

            if (admission == null)
                return false;

            admission.Status = status;
            admission.ReviewedAt = DateTime.UtcNow;

            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> DeleteAdmissionAsync(int id)
        {
            var admission = await _context.Admissions
                .Include(a => a.Documents)
                .FirstOrDefaultAsync(a => a.Id == id);

            if (admission == null)
                return false;

            _context.Admissions.Remove(admission);

            return await _context.SaveChangesAsync() > 0;
        }
    }
}