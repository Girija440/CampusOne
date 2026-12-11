
using CampusOne.Models;

namespace CampusOne.Interfaces
{
    public interface IExamService
    {
        Task<IEnumerable<Exam>> GetAllExamsAsync();

        Task<Exam?> GetExamByIdAsync(int id);

        Task<bool> CreateExamAsync(Exam exam);

        Task<bool> UpdateExamAsync(Exam exam);

        Task<IEnumerable<Mark>> GetStudentMarksAsync(int studentId);

        Task<bool> SaveMarkAsync(Mark mark);
    }
}
