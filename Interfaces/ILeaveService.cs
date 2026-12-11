
using CampusOne.Models;

namespace CampusOne.Interfaces
{
    public interface ILeaveService
    {
        Task<IEnumerable<LeaveRequest>> GetAllLeaveRequestsAsync();

        Task<IEnumerable<LeaveRequest>> GetUserLeaveRequestsAsync(string userId);

        Task<LeaveRequest?> GetLeaveRequestByIdAsync(int id);

        Task<bool> CreateLeaveRequestAsync(LeaveRequest leaveRequest);

        Task<bool> UpdateLeaveStatusAsync(int id, string status);
    }
}
