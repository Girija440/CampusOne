using System.Security.Claims;
using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Services
{
    /// <summary>
    /// Resolves domain profiles and teacher authorization scopes strictly from the authenticated Identity UserId.
    /// Prevents email-based fallback impersonation or cross-account linking.
    /// </summary>
    public sealed class PortalUserResolver : IPortalUserResolver
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public PortalUserResolver(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        public string? GetUserId(ClaimsPrincipal principal)
            => _userManager.GetUserId(principal);

        public async Task<Teacher?> ResolveTeacherAsync(ClaimsPrincipal principal, bool activeOnly = true)
        {
            var userId = GetUserId(principal);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return null;
            }

            return await _context.Teachers
                .FirstOrDefaultAsync(t => t.UserId == userId && (!activeOnly || t.IsActive));
        }

        public async Task<Student?> ResolveStudentAsync(
            ClaimsPrincipal principal,
            bool activeOnly = true,
            bool includeHierarchy = false)
        {
            var userId = GetUserId(principal);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return null;
            }

            IQueryable<Student> query = _context.Students;
            if (includeHierarchy)
            {
                query = query
                    .Include(s => s.AcademicClass)
                    .Include(s => s.AcademicGroup)
                    .Include(s => s.Section)
                        .ThenInclude(sec => sec!.ClassTeacher);
            }

            return await query
                .FirstOrDefaultAsync(s => s.UserId == userId && (!activeOnly || s.IsActive));
        }

        public async Task<Parent?> ResolveParentAsync(
            ClaimsPrincipal principal,
            bool includeChildren = true,
            bool activeParentOnly = true)
        {
            var userId = GetUserId(principal);
            if (string.IsNullOrWhiteSpace(userId))
            {
                return null;
            }

            IQueryable<Parent> query = _context.Parents;
            if (includeChildren)
            {
                query = query
                    .Include(p => p.StudentParents)
                        .ThenInclude(sp => sp.Student)
                            .ThenInclude(s => s!.AcademicClass)
                    .Include(p => p.StudentParents)
                        .ThenInclude(sp => sp.Student)
                            .ThenInclude(s => s!.AcademicGroup)
                    .Include(p => p.StudentParents)
                        .ThenInclude(sp => sp.Student)
                            .ThenInclude(s => s!.Section)
                                .ThenInclude(sec => sec!.ClassTeacher);
            }

            return await query
                .FirstOrDefaultAsync(p => p.UserId == userId && (!activeParentOnly || p.IsActive));
        }

        public async Task<List<Student>> ResolveParentChildrenAsync(ClaimsPrincipal principal, bool activeOnly = true)
        {
            var parent = await ResolveParentAsync(principal, includeChildren: true, activeParentOnly: true);
            if (parent == null)
            {
                return new List<Student>();
            }

            return parent.StudentParents
                .Where(sp => sp.Student != null && (!activeOnly || sp.Student.IsActive))
                .Select(sp => sp.Student!)
                .OrderBy(s => s.FirstName)
                .ToList();
        }

        public async Task<List<int>> ResolveAccessibleStudentIdsAsync(ClaimsPrincipal principal, bool activeOnly = true)
        {
            if (principal.IsInRole("Student"))
            {
                var student = await ResolveStudentAsync(principal, activeOnly: activeOnly, includeHierarchy: false);
                return student != null ? new List<int> { student.Id } : new List<int>();
            }

            var children = await ResolveParentChildrenAsync(principal, activeOnly: activeOnly);
            return children.Select(c => c.Id).ToList();
        }

        public async Task<TeacherScope?> ResolveCurrentTeacherScopeAsync(ClaimsPrincipal principal)
        {
            var teacher = await ResolveTeacherAsync(principal, activeOnly: true);
            if (teacher == null)
            {
                return null;
            }

            var sectionPairs = new HashSet<(int ClassId, int? SectionId)>();
            var groupSectionPairs = new HashSet<(int ClassId, int? GroupId, int? SectionId)>();
            var subjectScopes = new HashSet<(int ClassId, int? SectionId, int SubjectId)>();

            var ctSections = await _context.Sections
                .Where(s => s.ClassTeacherId == teacher.Id && s.IsActive)
                .Select(s => new { s.AcademicClassId, s.AcademicGroupId, s.Id })
                .ToListAsync();

            foreach (var s in ctSections)
            {
                sectionPairs.Add((s.AcademicClassId, s.Id));
                groupSectionPairs.Add((s.AcademicClassId, s.AcademicGroupId, s.Id));
            }

            var assignments = await _context.TeacherAssignments
                .Where(ta => ta.TeacherId == teacher.Id)
                .Select(ta => new { ta.AcademicClassId, ta.AcademicGroupId, ta.SectionId, ta.SubjectId })
                .ToListAsync();

            foreach (var ta in assignments)
            {
                sectionPairs.Add((ta.AcademicClassId, ta.SectionId));
                groupSectionPairs.Add((ta.AcademicClassId, ta.AcademicGroupId, ta.SectionId));
                subjectScopes.Add((ta.AcademicClassId, ta.SectionId, ta.SubjectId));
            }

            var timetables = await _context.Timetables
                .Where(t => t.TeacherId == teacher.Id)
                .Select(t => new { t.AcademicClassId, t.AcademicGroupId, t.SectionId, t.SubjectId })
                .ToListAsync();

            foreach (var tt in timetables)
            {
                sectionPairs.Add((tt.AcademicClassId, tt.SectionId));
                groupSectionPairs.Add((tt.AcademicClassId, tt.AcademicGroupId, tt.SectionId));
                subjectScopes.Add((tt.AcademicClassId, tt.SectionId, tt.SubjectId));
            }

            var classIds = sectionPairs.Select(p => p.ClassId).ToHashSet();
            return new TeacherScope(teacher.Id, classIds, sectionPairs, groupSectionPairs, subjectScopes);
        }
    }
}

