using CampusOne.Data;
using CampusOne.Interfaces;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Services
{
    public class DashboardService : IDashboardService
    {
        private readonly ApplicationDbContext _context;

        public DashboardService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<int> GetTotalStudentsAsync()
        {
            return await _context.Students
                .CountAsync(s => s.IsActive);
        }

        public async Task<int> GetTotalTeachersAsync()
        {
            return await _context.Teachers
                .CountAsync(t => t.IsActive);
        }

        public async Task<int> GetTotalAdmissionsAsync()
        {
            return await _context.Admissions.CountAsync();
        }

        public async Task<int> GetPendingAdmissionsAsync()
        {
            return await _context.Admissions
                .CountAsync(a => a.Status == "Submitted" ||
                                 a.Status == "UnderReview");
        }

        public async Task<int> GetTotalParentsAsync()
        {
            return await _context.Parents.CountAsync();
        }

        public async Task<decimal> GetPendingFeesAsync()
        {
            return await _context.StudentFees
                .Where(sf => sf.BalanceAmount > 0)
                .SumAsync(sf => (decimal?)sf.BalanceAmount) ?? 0;
        }
    }
}