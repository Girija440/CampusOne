using CampusOne.Models;

namespace CampusOne.Interfaces
{
    public interface ITimetableService
    {
        Task<IEnumerable<Timetable>> GetAllTimetablesAsync();
        Task<Timetable?> GetTimetableByIdAsync(int id);
        Task<string?> DetectConflictAsync(Timetable timetable);
        Task<bool> CreateTimetableAsync(Timetable timetable);
        Task<bool> UpdateTimetableAsync(Timetable timetable);
        Task<bool> DeleteTimetableAsync(int id);
    }
}
