using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Services
{
    public class LeaveService : ILeaveService
    {
        private readonly ApplicationDbContext _context;

        public LeaveService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<LeaveRequest>> GetAllLeaveRequestsAsync()
        {
            return await _context.LeaveRequests
                .OrderByDescending(l => l.CreatedAt)
                .ToListAsync();
        }

        public async Task<IEnumerable<LeaveRequest>> GetUserLeaveRequestsAsync(
            string userId)
        {
            return await _context.LeaveRequests
                .Where(l => l.UserId == userId)
                .OrderByDescending(l => l.CreatedAt)
                .ToListAsync();
        }

        public async Task<LeaveRequest?> GetLeaveRequestByIdAsync(int id)
        {
            return await _context.LeaveRequests
                .FirstOrDefaultAsync(l => l.Id == id);
        }

        public async Task<bool> CreateLeaveRequestAsync(
            LeaveRequest leaveRequest)
        {
            leaveRequest.Status = "Pending";
            leaveRequest.CreatedAt = DateTime.UtcNow;

            _context.LeaveRequests.Add(leaveRequest);

            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> UpdateLeaveStatusAsync(
            int id, string status)
        {
            var leaveRequest = await _context.LeaveRequests.FindAsync(id);

            if (leaveRequest == null)
                return false;

            var allowedStatuses = new[]
            {
                "Approved",
                "Rejected"
            };

            if (!allowedStatuses.Contains(status))
                return false;

            if (leaveRequest.Status != "Pending")
                return false;

            leaveRequest.Status = status;
            leaveRequest.ReviewedAt = DateTime.UtcNow;

            return await _context.SaveChangesAsync() > 0;
        }
    }
}