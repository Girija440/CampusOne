
using CampusOne.Models;

namespace CampusOne.Interfaces
{
    public interface IFeeService
    {
        Task<IEnumerable<FeeStructure>> GetAllFeeStructuresAsync();

        Task<FeeStructure?> GetFeeStructureByIdAsync(int id);

        Task<bool> CreateFeeStructureAsync(FeeStructure feeStructure);

        Task<IEnumerable<StudentFee>> GetStudentFeesAsync(int studentId);

        Task<bool> AssignFeeAsync(StudentFee studentFee);
    }
}
