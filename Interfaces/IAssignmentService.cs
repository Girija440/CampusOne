using CampusOne.Models;

namespace CampusOne.Interfaces
{
    public interface IAssignmentService
    {
        Task<IEnumerable<Assignment>> GetAllAssignmentsAsync();
        Task<Assignment?> GetAssignmentByIdAsync(int id);
        Task<AssignmentSubmission?> GetSubmissionByIdAsync(int submissionId);
        Task<bool> CreateAssignmentAsync(Assignment assignment);
        Task<bool> UpdateAssignmentAsync(Assignment assignment);
        Task<bool> SetAssignmentActiveAsync(int id, bool isActive);
        Task<(bool Success, string? ErrorMessage)> CreateSubmissionAsync(AssignmentSubmission submission);
        Task<(bool Success, string? ErrorMessage)> EvaluateSubmissionAsync(
            int submissionId,
            decimal marksObtained,
            string? feedback,
            string evaluatorUserId);
    }
}

