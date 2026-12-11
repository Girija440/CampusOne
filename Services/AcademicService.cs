using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Services
{
    public class AcademicService : IAcademicService
    {
        private readonly ApplicationDbContext _context;

        public AcademicService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<AcademicYear>> GetAllAcademicYearsAsync()
        {
            return await _context.AcademicYears
                .Include(a => a.AcademicClasses)
                .OrderByDescending(a => a.StartDate)
                .ToListAsync();
        }

        public async Task<bool> CreateAcademicYearAsync(AcademicYear year)
        {
            if (year.IsCurrent)
            {
                var existing = await _context.AcademicYears.Where(y => y.IsCurrent).ToListAsync();
                foreach (var y in existing) y.IsCurrent = false;
            }

            _context.AcademicYears.Add(year);
            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> SetCurrentAcademicYearAsync(int id)
        {
            var years = await _context.AcademicYears.ToListAsync();
            var target = years.FirstOrDefault(y => y.Id == id);
            if (target == null) return false;

            foreach (var y in years)
            {
                y.IsCurrent = y.Id == id;
            }

            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<(bool Success, string? Error)> DeleteAcademicYearAsync(int id)
        {
            var year = await _context.AcademicYears.FindAsync(id);
            if (year == null) return (false, "Academic year not found.");

            var inUse = await _context.AcademicClasses.AnyAsync(c => c.AcademicYearId == id)
                || await _context.Admissions.AnyAsync(a => a.AcademicYearId == id)
                || await _context.Exams.AnyAsync(e => e.AcademicYearId == id)
                || await _context.FeeStructures.AnyAsync(f => f.AcademicYearId == id);
            if (inUse)
            {
                return (false, "Cannot delete an academic year that is linked to classes, admissions, exams, or fees.");
            }

            _context.AcademicYears.Remove(year);
            return (await _context.SaveChangesAsync() > 0, null);
        }

        public async Task<IEnumerable<AcademicClass>> GetAllClassesAsync()
        {
            return await _context.AcademicClasses
                .Include(c => c.AcademicYear)
                .Include(c => c.Sections)
                .Include(c => c.Subjects)
                .Include(c => c.AcademicGroups)
                .Include(c => c.Students)
                .OrderBy(c => c.DisplayOrder == 0 ? int.MaxValue : c.DisplayOrder)
                .ThenBy(c => c.Name)
                .ToListAsync();
        }

        public async Task<IEnumerable<AcademicClass>> GetActiveClassesAsync()
        {
            return await _context.AcademicClasses
                .Include(c => c.AcademicYear)
                .Include(c => c.Sections.Where(s => s.IsActive))
                .Include(c => c.Subjects.Where(s => s.IsActive))
                .Include(c => c.AcademicGroups.Where(g => g.IsActive))
                .Where(c => c.IsActive)
                .OrderBy(c => c.DisplayOrder == 0 ? int.MaxValue : c.DisplayOrder)
                .ThenBy(c => c.Name)
                .ToListAsync();
        }

        public async Task<bool> CreateAcademicClassAsync(AcademicClass academicClass)
        {
            var normalized = academicClass.Name.Trim();
            var exists = await _context.AcademicClasses.AnyAsync(c =>
                c.AcademicYearId == academicClass.AcademicYearId &&
                c.Name.ToLower() == normalized.ToLower());
            if (exists) return false;

            academicClass.Name = normalized;
            if (academicClass.DisplayOrder <= 0)
            {
                var maxOrder = await _context.AcademicClasses.MaxAsync(c => (int?)c.DisplayOrder) ?? 0;
                academicClass.DisplayOrder = maxOrder + 1;
            }

            _context.AcademicClasses.Add(academicClass);
            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> UpdateAcademicClassAsync(AcademicClass academicClass)
        {
            var existing = await _context.AcademicClasses.FindAsync(academicClass.Id);
            if (existing == null) return false;

            var normalized = academicClass.Name.Trim();
            var duplicate = await _context.AcademicClasses.AnyAsync(c =>
                c.Id != academicClass.Id &&
                c.AcademicYearId == academicClass.AcademicYearId &&
                c.Name.ToLower() == normalized.ToLower());
            if (duplicate) return false;

            existing.Name = normalized;
            existing.AcademicYearId = academicClass.AcademicYearId;
            if (academicClass.DisplayOrder > 0)
                existing.DisplayOrder = academicClass.DisplayOrder;
            existing.IsHigherSecondary = academicClass.IsHigherSecondary;
            existing.IsActive = academicClass.IsActive;
            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<(bool Success, bool IsActive)> ToggleClassActiveAsync(int id)
        {
            var existing = await _context.AcademicClasses.FindAsync(id);
            if (existing == null) return (false, false);

            existing.IsActive = !existing.IsActive;
            await _context.SaveChangesAsync();
            return (true, existing.IsActive);
        }

        public async Task<(bool Success, string? Error)> DeleteAcademicClassAsync(int id)
        {
            var cls = await _context.AcademicClasses.FindAsync(id);
            if (cls == null) return (false, "Class not found.");

            var inUse = await _context.Sections.AnyAsync(s => s.AcademicClassId == id)
                || await _context.Subjects.AnyAsync(s => s.AcademicClassId == id)
                || await _context.AcademicGroups.AnyAsync(g => g.AcademicClassId == id)
                || await _context.Students.AnyAsync(s => s.AcademicClassId == id)
                || await _context.Admissions.AnyAsync(a => a.AcademicClassId == id);
            if (inUse)
            {
                return (false, "Cannot delete a class with linked sections, streams, subjects, students, or admissions.");
            }

            _context.AcademicClasses.Remove(cls);
            return (await _context.SaveChangesAsync() > 0, null);
        }

        public async Task<IEnumerable<Section>> GetAllSectionsAsync()
        {
            return await _context.Sections
                .Include(s => s.AcademicClass)
                    .ThenInclude(c => c!.AcademicYear)
                .Include(s => s.AcademicGroup)
                .Include(s => s.ClassTeacher)
                .Include(s => s.Students)
                .OrderBy(s => s.AcademicClass!.DisplayOrder == 0 ? int.MaxValue : s.AcademicClass.DisplayOrder)
                .ThenBy(s => s.AcademicClass!.Name)
                .ThenBy(s => s.AcademicGroup != null ? s.AcademicGroup.Name : "")
                .ThenBy(s => s.Name)
                .ToListAsync();
        }

        public async Task<Section?> GetSectionByIdAsync(int id)
        {
            return await _context.Sections
                .Include(s => s.AcademicClass)
                    .ThenInclude(c => c!.AcademicYear)
                .Include(s => s.AcademicGroup)
                .Include(s => s.ClassTeacher)
                .Include(s => s.Students)
                .FirstOrDefaultAsync(s => s.Id == id);
        }

        public async Task<bool> CreateSectionAsync(Section section)
        {
            var (success, _) = await CreateSectionDetailedAsync(section);
            return success;
        }

        public async Task<(bool Success, string? Error)> CreateSectionDetailedAsync(Section section)
        {
            var cls = await _context.AcademicClasses.FindAsync(section.AcademicClassId);
            if (cls == null) return (false, "Selected Standard / Class does not exist.");

            if (section.AcademicGroupId.HasValue)
            {
                var grp = await _context.AcademicGroups.FirstOrDefaultAsync(g =>
                    g.Id == section.AcademicGroupId.Value && g.AcademicClassId == section.AcademicClassId);
                if (grp == null) return (false, "Selected Stream / Group does not belong to the chosen Standard.");
            }
            else if (cls.IsHigherSecondary)
            {
                var hasGroups = await _context.AcademicGroups.AnyAsync(g => g.AcademicClassId == cls.Id && g.IsActive);
                if (hasGroups)
                    return (false, "Please select an Academic Stream / Group for 11th or 12th Standard sections.");
            }

            if (section.ClassTeacherId.HasValue)
            {
                var teacherExists = await _context.Teachers.AnyAsync(t => t.Id == section.ClassTeacherId.Value && t.IsActive);
                if (!teacherExists) return (false, "Selected Class Teacher is invalid or inactive.");
            }

            var normalizedName = section.Name.Trim();
            var duplicate = await _context.Sections.AnyAsync(s =>
                s.AcademicClassId == section.AcademicClassId &&
                s.AcademicGroupId == section.AcademicGroupId &&
                s.Name.ToLower() == normalizedName.ToLower());
            if (duplicate)
                return (false, $"Section '{normalizedName}' already exists for this standard and stream.");

            section.Name = normalizedName;
            _context.Sections.Add(section);
            return (await _context.SaveChangesAsync() > 0, null);
        }

        public async Task<(bool Success, string? Error)> UpdateSectionAsync(Section section)
        {
            var existing = await _context.Sections.FindAsync(section.Id);
            if (existing == null) return (false, "Section not found.");

            var cls = await _context.AcademicClasses.FindAsync(section.AcademicClassId);
            if (cls == null) return (false, "Selected Standard / Class does not exist.");

            if (section.AcademicGroupId.HasValue)
            {
                var grp = await _context.AcademicGroups.FirstOrDefaultAsync(g =>
                    g.Id == section.AcademicGroupId.Value && g.AcademicClassId == section.AcademicClassId);
                if (grp == null) return (false, "Selected Stream / Group does not belong to the chosen Standard.");
            }

            if (section.ClassTeacherId.HasValue)
            {
                var teacherExists = await _context.Teachers.AnyAsync(t => t.Id == section.ClassTeacherId.Value && t.IsActive);
                if (!teacherExists) return (false, "Selected Class Teacher is invalid or inactive.");
            }

            var normalizedName = section.Name.Trim();
            var duplicate = await _context.Sections.AnyAsync(s =>
                s.Id != section.Id &&
                s.AcademicClassId == section.AcademicClassId &&
                s.AcademicGroupId == section.AcademicGroupId &&
                s.Name.ToLower() == normalizedName.ToLower());
            if (duplicate)
                return (false, $"Section '{normalizedName}' already exists for this standard and stream.");

            existing.Name = normalizedName;
            existing.AcademicClassId = section.AcademicClassId;
            existing.AcademicGroupId = section.AcademicGroupId;
            existing.ClassTeacherId = section.ClassTeacherId;
            existing.IsActive = section.IsActive;

            await _context.SaveChangesAsync();
            return (true, null);
        }

        public async Task<(bool Success, bool IsActive)> ToggleSectionActiveAsync(int id)
        {
            var existing = await _context.Sections.FindAsync(id);
            if (existing == null) return (false, false);

            existing.IsActive = !existing.IsActive;
            await _context.SaveChangesAsync();
            return (true, existing.IsActive);
        }

        public async Task<(bool Success, string? Error)> DeleteSectionAsync(int id)
        {
            var section = await _context.Sections.FindAsync(id);
            if (section == null) return (false, "Section not found.");

            var inUse = await _context.Students.AnyAsync(s => s.SectionId == id)
                || await _context.Timetables.AnyAsync(t => t.SectionId == id)
                || await _context.TeacherAssignments.AnyAsync(ta => ta.SectionId == id);
            if (inUse)
            {
                return (false, "Cannot delete a section with linked students, timetable entries, or teacher assignments. Deactivate it instead.");
            }

            _context.Sections.Remove(section);
            return (await _context.SaveChangesAsync() > 0, null);
        }

        public async Task<IEnumerable<AcademicGroup>> GetAllGroupsAsync()
        {
            return await _context.AcademicGroups
                .Include(g => g.AcademicClass)
                    .ThenInclude(c => c!.AcademicYear)
                .Include(g => g.AcademicYear)
                .Include(g => g.GroupSubjects)
                    .ThenInclude(gs => gs.Subject)
                .Include(g => g.Sections)
                .Include(g => g.Students)
                .OrderBy(g => g.AcademicClass!.DisplayOrder == 0 ? int.MaxValue : g.AcademicClass.DisplayOrder)
                .ThenBy(g => g.Name)
                .ToListAsync();
        }

        public async Task<IEnumerable<AcademicGroup>> GetGroupsByClassAsync(int academicClassId, bool activeOnly = false)
        {
            var query = _context.AcademicGroups
                .Include(g => g.GroupSubjects)
                    .ThenInclude(gs => gs.Subject)
                .Where(g => g.AcademicClassId == academicClassId);

            if (activeOnly)
                query = query.Where(g => g.IsActive);

            return await query.OrderBy(g => g.Name).ToListAsync();
        }

        public async Task<AcademicGroup?> GetGroupByIdAsync(int id)
        {
            return await _context.AcademicGroups
                .Include(g => g.AcademicClass)
                    .ThenInclude(c => c!.Subjects)
                .Include(g => g.AcademicYear)
                .Include(g => g.GroupSubjects)
                    .ThenInclude(gs => gs.Subject)
                .Include(g => g.Sections)
                .Include(g => g.Students)
                .FirstOrDefaultAsync(g => g.Id == id);
        }

        public async Task<(bool Success, string? Error)> CreateGroupAsync(AcademicGroup group, IEnumerable<int> subjectIds)
        {
            var cls = await _context.AcademicClasses.FindAsync(group.AcademicClassId);
            if (cls == null) return (false, "Selected Standard does not exist.");

            var normalized = group.Name.Trim();
            var duplicate = await _context.AcademicGroups.AnyAsync(g =>
                g.AcademicClassId == group.AcademicClassId &&
                g.AcademicYearId == cls.AcademicYearId &&
                g.Name.ToLower() == normalized.ToLower());
            if (duplicate)
                return (false, $"Stream '{normalized}' already exists for {cls.Name}.");

            group.Name = normalized;
            group.Code = string.IsNullOrWhiteSpace(group.Code) ? null : group.Code.Trim().ToUpperInvariant();
            group.AcademicYearId = cls.AcademicYearId;

            var validSubjectIds = await _context.Subjects
                .Where(s => s.AcademicClassId == group.AcademicClassId && subjectIds.Contains(s.Id))
                .Select(s => s.Id)
                .Distinct()
                .ToListAsync();

            _context.AcademicGroups.Add(group);
            await _context.SaveChangesAsync();

            foreach (var subId in validSubjectIds)
            {
                _context.AcademicGroupSubjects.Add(new AcademicGroupSubject
                {
                    AcademicGroupId = group.Id,
                    SubjectId = subId
                });
            }
            if (validSubjectIds.Count > 0)
                await _context.SaveChangesAsync();

            return (true, null);
        }

        public async Task<(bool Success, string? Error)> UpdateGroupAsync(AcademicGroup group, IEnumerable<int> subjectIds)
        {
            var existing = await _context.AcademicGroups
                .Include(g => g.GroupSubjects)
                .FirstOrDefaultAsync(g => g.Id == group.Id);
            if (existing == null) return (false, "Stream / Group not found.");

            var cls = await _context.AcademicClasses.FindAsync(group.AcademicClassId);
            if (cls == null) return (false, "Selected Standard does not exist.");

            var normalized = group.Name.Trim();
            var duplicate = await _context.AcademicGroups.AnyAsync(g =>
                g.Id != group.Id &&
                g.AcademicClassId == group.AcademicClassId &&
                g.AcademicYearId == cls.AcademicYearId &&
                g.Name.ToLower() == normalized.ToLower());
            if (duplicate)
                return (false, $"Stream '{normalized}' already exists for {cls.Name}.");

            existing.Name = normalized;
            existing.Code = string.IsNullOrWhiteSpace(group.Code) ? null : group.Code.Trim().ToUpperInvariant();
            existing.AcademicClassId = group.AcademicClassId;
            existing.AcademicYearId = cls.AcademicYearId;
            existing.IsActive = group.IsActive;

            var validSubjectIds = await _context.Subjects
                .Where(s => s.AcademicClassId == group.AcademicClassId && subjectIds.Contains(s.Id))
                .Select(s => s.Id)
                .Distinct()
                .ToListAsync();

            var toRemove = existing.GroupSubjects.Where(gs => !validSubjectIds.Contains(gs.SubjectId)).ToList();
            if (toRemove.Count > 0)
                _context.AcademicGroupSubjects.RemoveRange(toRemove);

            var currentIds = existing.GroupSubjects.Select(gs => gs.SubjectId).ToHashSet();
            foreach (var subId in validSubjectIds.Where(id => !currentIds.Contains(id)))
            {
                _context.AcademicGroupSubjects.Add(new AcademicGroupSubject
                {
                    AcademicGroupId = existing.Id,
                    SubjectId = subId
                });
            }

            await _context.SaveChangesAsync();
            return (true, null);
        }

        public async Task<(bool Success, bool IsActive)> ToggleGroupActiveAsync(int id)
        {
            var existing = await _context.AcademicGroups.FindAsync(id);
            if (existing == null) return (false, false);

            existing.IsActive = !existing.IsActive;
            await _context.SaveChangesAsync();
            return (true, existing.IsActive);
        }

        public async Task<(bool Success, string? Error)> DeleteGroupAsync(int id)
        {
            var group = await _context.AcademicGroups
                .Include(g => g.GroupSubjects)
                .FirstOrDefaultAsync(g => g.Id == id);
            if (group == null) return (false, "Stream / Group not found.");

            var inUse = await _context.Sections.AnyAsync(s => s.AcademicGroupId == id)
                || await _context.Students.AnyAsync(s => s.AcademicGroupId == id)
                || await _context.Exams.AnyAsync(e => e.AcademicGroupId == id)
                || await _context.Timetables.AnyAsync(t => t.AcademicGroupId == id)
                || await _context.TeacherAssignments.AnyAsync(ta => ta.AcademicGroupId == id);
            if (inUse)
                return (false, "Cannot delete a stream that has linked sections, students, exams, or timetables. Deactivate it instead.");

            _context.AcademicGroupSubjects.RemoveRange(group.GroupSubjects);
            _context.AcademicGroups.Remove(group);
            return (await _context.SaveChangesAsync() > 0, null);
        }

        public async Task<IEnumerable<Subject>> GetAllSubjectsAsync()
        {
            return await _context.Subjects
                .Include(s => s.AcademicClass)
                .Include(s => s.AcademicGroupSubjects)
                    .ThenInclude(gs => gs.AcademicGroup)
                .OrderBy(s => s.AcademicClass!.DisplayOrder == 0 ? int.MaxValue : s.AcademicClass.DisplayOrder)
                .ThenBy(s => s.AcademicClass!.Name)
                .ThenBy(s => s.Name)
                .ToListAsync();
        }

        public async Task<IEnumerable<Subject>> GetApplicableSubjectsAsync(int academicClassId, int? academicGroupId)
        {
            if (academicGroupId.HasValue)
            {
                var groupSubjects = await _context.AcademicGroupSubjects
                    .Include(gs => gs.Subject)
                    .Where(gs => gs.AcademicGroupId == academicGroupId.Value &&
                                 gs.Subject != null &&
                                 gs.Subject.AcademicClassId == academicClassId &&
                                 gs.Subject.IsActive)
                    .Select(gs => gs.Subject!)
                    .OrderBy(s => s.Name)
                    .ToListAsync();

                if (groupSubjects.Count > 0)
                    return groupSubjects;
            }

            return await _context.Subjects
                .Where(s => s.AcademicClassId == academicClassId && s.IsActive)
                .OrderBy(s => s.Name)
                .ToListAsync();
        }

        public async Task<bool> CreateSubjectAsync(Subject subject)
        {
            var (success, _) = await CreateSubjectDetailedAsync(subject);
            return success;
        }

        public async Task<(bool Success, string? Error)> CreateSubjectDetailedAsync(Subject subject)
        {
            var classExists = await _context.AcademicClasses.AnyAsync(c => c.Id == subject.AcademicClassId);
            if (!classExists) return (false, "Selected Standard / Class does not exist.");

            var normalized = subject.Name.Trim();
            var duplicate = await _context.Subjects.AnyAsync(s =>
                s.AcademicClassId == subject.AcademicClassId &&
                s.Name.ToLower() == normalized.ToLower());
            if (duplicate)
                return (false, $"Subject '{normalized}' already exists for the selected standard.");

            subject.Name = normalized;
            subject.SubjectCode = string.IsNullOrWhiteSpace(subject.SubjectCode) ? null : subject.SubjectCode.Trim().ToUpperInvariant();
            _context.Subjects.Add(subject);
            return (await _context.SaveChangesAsync() > 0, null);
        }

        public async Task<bool> UpdateSubjectAsync(Subject subject)
        {
            var (success, _) = await UpdateSubjectDetailedAsync(subject);
            return success;
        }

        public async Task<(bool Success, string? Error)> UpdateSubjectDetailedAsync(Subject subject)
        {
            var existing = await _context.Subjects.FindAsync(subject.Id);
            if (existing == null) return (false, "Subject not found.");

            var classExists = await _context.AcademicClasses.AnyAsync(c => c.Id == subject.AcademicClassId);
            if (!classExists) return (false, "Selected Standard / Class does not exist.");

            var normalized = subject.Name.Trim();
            var duplicate = await _context.Subjects.AnyAsync(s =>
                s.Id != subject.Id &&
                s.AcademicClassId == subject.AcademicClassId &&
                s.Name.ToLower() == normalized.ToLower());
            if (duplicate)
                return (false, $"Subject '{normalized}' already exists for the selected standard.");

            existing.Name = normalized;
            existing.SubjectCode = string.IsNullOrWhiteSpace(subject.SubjectCode) ? null : subject.SubjectCode.Trim().ToUpperInvariant();
            existing.AcademicClassId = subject.AcademicClassId;
            existing.IsActive = subject.IsActive;
            await _context.SaveChangesAsync();
            return (true, null);
        }

        public async Task<(bool Success, bool IsActive)> ToggleSubjectActiveAsync(int id)
        {
            var existing = await _context.Subjects.FindAsync(id);
            if (existing == null) return (false, false);

            existing.IsActive = !existing.IsActive;
            await _context.SaveChangesAsync();
            return (true, existing.IsActive);
        }

        public async Task<(bool Success, string? Error)> DeleteSubjectAsync(int id)
        {
            var subject = await _context.Subjects.FindAsync(id);
            if (subject == null) return (false, "Subject not found.");

            var inUse = await _context.Timetables.AnyAsync(t => t.SubjectId == id)
                || await _context.ExamSubjects.AnyAsync(es => es.SubjectId == id)
                || await _context.TeacherAssignments.AnyAsync(ta => ta.SubjectId == id)
                || await _context.AcademicGroupSubjects.AnyAsync(gs => gs.SubjectId == id);
            if (inUse)
            {
                return (false, "Cannot delete a subject assigned to streams, timetables, exams, or teachers. Deactivate it instead.");
            }

            _context.Subjects.Remove(subject);
            return (await _context.SaveChangesAsync() > 0, null);
        }
    }
}