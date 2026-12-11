
using CampusOne.Models;

namespace CampusOne.Interfaces
{
    public interface IAdmissionService
    {
        Task<IEnumerable<Admission>> GetAllAdmissionsAsync();

        Task<Admission?> GetAdmissionByIdAsync(int id);

        Task<Admission?> GetAdmissionByApplicationNumberAsync(string applicationNumber);

        Task<bool> CreateAdmissionAsync(Admission admission);

        Task<bool> UpdateAdmissionStatusAsync(int id, string status);

        Task<bool> DeleteAdmissionAsync(int id);
    }
}
