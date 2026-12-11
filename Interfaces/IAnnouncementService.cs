
using CampusOne.Models;

namespace CampusOne.Interfaces
{
    public interface IAnnouncementService
    {
        Task<IEnumerable<Announcement>> GetAllAnnouncementsAsync();

        Task<Announcement?> GetAnnouncementByIdAsync(int id);

        Task<bool> CreateAnnouncementAsync(Announcement announcement);

        Task<bool> UpdateAnnouncementAsync(Announcement announcement);

        Task<bool> DeleteAnnouncementAsync(int id);
    }
}
