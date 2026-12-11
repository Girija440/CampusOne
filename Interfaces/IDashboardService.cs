
namespace CampusOne.Interfaces
{
    public interface IDashboardService
    {
        Task<int> GetTotalStudentsAsync();

        Task<int> GetTotalTeachersAsync();

        Task<int> GetTotalAdmissionsAsync();

        Task<int> GetPendingAdmissionsAsync();

        Task<int> GetTotalParentsAsync();

        Task<decimal> GetPendingFeesAsync();
    }
}
