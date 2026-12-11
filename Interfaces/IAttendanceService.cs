
using CampusOne.Models;

namespace CampusOne.Interfaces
{
    public interface IAttendanceService
    {
        Task<IEnumerable<Attendance>> GetAllAttendanceAsync();

        Task<IEnumerable<Attendance>> GetAttendanceByStudentAsync(int studentId);

        Task<bool> MarkAttendanceAsync(Attendance attendance);

        Task<bool> UpdateAttendanceAsync(Attendance attendance);

        Task<bool> DeleteAttendanceAsync(int id);
    }
}
