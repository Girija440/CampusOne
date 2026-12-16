using System.Security.Claims;
using CampusOne.Models;

namespace CampusOne.Interfaces
{
    public sealed record TeacherScope(
        int TeacherId,
        HashSet<int> ClassIds,
        HashSet<(int ClassId, int? SectionId)> SectionPairs,
        HashSet<(int ClassId, int? GroupId, int? SectionId)> GroupSectionPairs,
        HashSet<(int ClassId, int? SectionId, int SubjectId)> SubjectScopes)
    {
        public bool CoversSection(int classId, int? sectionId)
            => SectionPairs.Contains((classId, null))
               || (sectionId.HasValue && SectionPairs.Contains((classId, sectionId.Value)));

        public bool CoversStudent(Student student)
            => GroupSectionPairs.Contains((student.AcademicClassId, null, null))
               || GroupSectionPairs.Contains((student.AcademicClassId, student.AcademicGroupId, null))
               || (student.SectionId.HasValue &&
                   (SectionPairs.Contains((student.AcademicClassId, student.SectionId.Value))
                    || GroupSectionPairs.Contains((student.AcademicClassId, student.AcademicGroupId, student.SectionId.Value))));

        public bool CoversExamSubject(int classId, int? sectionId, int subjectId)
            => SubjectScopes.Any(s =>
                s.ClassId == classId
                && s.SubjectId == subjectId
                && (!sectionId.HasValue || !s.SectionId.HasValue || s.SectionId.Value == sectionId.Value));

        public (bool AllowAllSectionsInClass, HashSet<int> AllowedSectionIds) GetSubjectSectionAccess(int classId, int subjectId)
        {
            var matches = SubjectScopes
                .Where(s => s.ClassId == classId && s.SubjectId == subjectId)
                .ToList();

            if (matches.Count == 0)
            {
                return (false, new HashSet<int>());
            }

            if (matches.Any(m => !m.SectionId.HasValue))
            {
                return (true, new HashSet<int>());
            }

            return (false, matches.Where(m => m.SectionId.HasValue).Select(m => m.SectionId!.Value).ToHashSet());
        }
    }

    public interface IPortalUserResolver
    {
        string? GetUserId(ClaimsPrincipal principal);

        Task<Teacher?> ResolveTeacherAsync(ClaimsPrincipal principal, bool activeOnly = true);

        Task<Student?> ResolveStudentAsync(ClaimsPrincipal principal, bool activeOnly = true, bool includeHierarchy = false);

        Task<Parent?> ResolveParentAsync(ClaimsPrincipal principal, bool includeChildren = true, bool activeParentOnly = true);

        Task<List<Student>> ResolveParentChildrenAsync(ClaimsPrincipal principal, bool activeOnly = true);

        Task<List<int>> ResolveAccessibleStudentIdsAsync(ClaimsPrincipal principal, bool activeOnly = true);

        Task<TeacherScope?> ResolveCurrentTeacherScopeAsync(ClaimsPrincipal principal);
    }
}

