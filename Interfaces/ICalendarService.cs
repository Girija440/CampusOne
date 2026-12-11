using CampusOne.Models;

namespace CampusOne.Interfaces
{
    public interface ICalendarService
    {
        Task<IEnumerable<AcademicEvent>> GetAllEventsAsync();
        Task<AcademicEvent?> GetEventByIdAsync(int id);
        Task<bool> CreateEventAsync(AcademicEvent academicEvent);
        Task<bool> UpdateEventAsync(AcademicEvent academicEvent);
        Task<bool> SetEventActiveAsync(int id, bool isActive);
        Task<bool> DeleteEventAsync(int id);
    }
}

