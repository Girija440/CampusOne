using CampusOne.Models;

namespace CampusOne.Interfaces
{
    public interface IAcademicService
    {
        Task<IEnumerable<AcademicYear>> GetAllAcademicYearsAsync();
        Task<bool> CreateAcademicYearAsync(AcademicYear year);
        Task<bool> SetCurrentAcademicYearAsync(int id);
        Task<(bool Success, string? Error)> DeleteAcademicYearAsync(int id);

        Task<IEnumerable<AcademicClass>> GetAllClassesAsync();
        Task<IEnumerable<AcademicClass>> GetActiveClassesAsync();
        Task<bool> CreateAcademicClassAsync(AcademicClass academicClass);
        Task<bool> UpdateAcademicClassAsync(AcademicClass academicClass);
        Task<(bool Success, bool IsActive)> ToggleClassActiveAsync(int id);
        Task<(bool Success, string? Error)> DeleteAcademicClassAsync(int id);

        Task<IEnumerable<Section>> GetAllSectionsAsync();
        Task<Section?> GetSectionByIdAsync(int id);
        Task<bool> CreateSectionAsync(Section section);
        Task<(bool Success, string? Error)> CreateSectionDetailedAsync(Section section);
        Task<(bool Success, string? Error)> UpdateSectionAsync(Section section);
        Task<(bool Success, bool IsActive)> ToggleSectionActiveAsync(int id);
        Task<(bool Success, string? Error)> DeleteSectionAsync(int id);

        Task<IEnumerable<AcademicGroup>> GetAllGroupsAsync();
        Task<IEnumerable<AcademicGroup>> GetGroupsByClassAsync(int academicClassId, bool activeOnly = false);
        Task<AcademicGroup?> GetGroupByIdAsync(int id);
        Task<(bool Success, string? Error)> CreateGroupAsync(AcademicGroup group, IEnumerable<int> subjectIds);
        Task<(bool Success, string? Error)> UpdateGroupAsync(AcademicGroup group, IEnumerable<int> subjectIds);
        Task<(bool Success, bool IsActive)> ToggleGroupActiveAsync(int id);
        Task<(bool Success, string? Error)> DeleteGroupAsync(int id);

        Task<IEnumerable<Subject>> GetAllSubjectsAsync();
        Task<IEnumerable<Subject>> GetApplicableSubjectsAsync(int academicClassId, int? academicGroupId);
        Task<bool> CreateSubjectAsync(Subject subject);
        Task<(bool Success, string? Error)> CreateSubjectDetailedAsync(Subject subject);
        Task<bool> UpdateSubjectAsync(Subject subject);
        Task<(bool Success, string? Error)> UpdateSubjectDetailedAsync(Subject subject);
        Task<(bool Success, bool IsActive)> ToggleSubjectActiveAsync(int id);
        Task<(bool Success, string? Error)> DeleteSubjectAsync(int id);
    }
}
