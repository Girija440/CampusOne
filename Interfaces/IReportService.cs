using CampusOne.ViewModels;

namespace CampusOne.Interfaces
{
    public interface IReportService
    {
        Task<ReportDashboardViewModel> BuildReportAsync(
            string role,
            string? userId,
            string? email,
            ReportFilterViewModel filters);
    }
}

