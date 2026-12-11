
using CampusOne.Models;

namespace CampusOne.Interfaces
{
    public interface ITeacherService
    {
        Task<IEnumerable<Teacher>> GetAllTeachersAsync();

        Task<Teacher?> GetTeacherByIdAsync(int id);

        Task<bool> CreateTeacherAsync(Teacher teacher);

        Task<bool> UpdateTeacherAsync(Teacher teacher);

        Task<bool> DeleteTeacherAsync(int id);
    }
}
