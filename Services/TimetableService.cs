using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Services
{
    public class TimetableService : ITimetableService
    {
        private readonly ApplicationDbContext _context;

        public TimetableService(ApplicationDbContext context)
        {
            _context = context;
        }

        private static readonly HashSet<string> ValidDays = new(StringComparer.OrdinalIgnoreCase)
        {
            "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"
        };

        public async Task<IEnumerable<Timetable>> GetAllTimetablesAsync()
        {
            return await _context.Timetables
                .Include(t => t.AcademicYear)
                .Include(t => t.AcademicClass)
                    .ThenInclude(c => c!.AcademicYear)
                .Include(t => t.AcademicGroup)
                .Include(t => t.Section)
                .Include(t => t.Subject)
                .Include(t => t.Teacher)
                .OrderBy(t => t.DayOfWeek)
                .ThenBy(t => t.PeriodNumber)
                .ThenBy(t => t.StartTime)
                .ToListAsync();
        }

        public async Task<Timetable?> GetTimetableByIdAsync(int id)
        {
            return await _context.Timetables
                .Include(t => t.AcademicYear)
                .Include(t => t.AcademicClass)
                    .ThenInclude(c => c!.AcademicYear)
                .Include(t => t.AcademicGroup)
                .Include(t => t.Section)
                .Include(t => t.Subject)
                .Include(t => t.Teacher)
                .FirstOrDefaultAsync(t => t.Id == id);
        }

        public async Task<string?> DetectConflictAsync(Timetable candidate)
        {
            if (string.IsNullOrWhiteSpace(candidate.DayOfWeek) || !ValidDays.Contains(candidate.DayOfWeek.Trim()))
            {
                return "Please select a valid weekday (Monday through Saturday).";
            }

            if (!candidate.PeriodNumber.HasValue || candidate.PeriodNumber.Value < 1 || candidate.PeriodNumber.Value > 12)
            {
                return "Period number must be between 1 and 12.";
            }

            if (candidate.EndTime <= candidate.StartTime)
            {
                return "End time must be later than start time.";
            }

            var candidateYearId = candidate.AcademicYearId
                ?? await _context.AcademicClasses
                    .Where(c => c.Id == candidate.AcademicClassId)
                    .Select(c => (int?)c.AcademicYearId)
                    .FirstOrDefaultAsync();

            var sameDayEntries = await _context.Timetables
                .Include(t => t.AcademicClass)
                .Include(t => t.Section)
                .Include(t => t.Subject)
                .Include(t => t.Teacher)
                .Where(t => t.DayOfWeek == candidate.DayOfWeek && t.Id != candidate.Id)
                .ToListAsync();

            foreach (var existing in sameDayEntries)
            {
                var existingYearId = existing.AcademicYearId ?? existing.AcademicClass?.AcademicYearId;
                if (candidateYearId.HasValue && existingYearId.HasValue && candidateYearId.Value != existingYearId.Value)
                {
                    continue;
                }

                var samePeriod = existing.PeriodNumber.HasValue && existing.PeriodNumber.Value == candidate.PeriodNumber.Value;
                var timeOverlaps = candidate.StartTime < existing.EndTime && candidate.EndTime > existing.StartTime;
                if (!samePeriod && !timeOverlaps) continue;

                var slotReason = samePeriod && timeOverlaps
                    ? $"Period {existing.PeriodNumber} ({existing.StartTime:hh\\:mm}–{existing.EndTime:hh\\:mm})"
                    : samePeriod
                        ? $"Period {existing.PeriodNumber}"
                        : $"{existing.StartTime:hh\\:mm}–{existing.EndTime:hh\\:mm}";

                if (existing.TeacherId == candidate.TeacherId)
                {
                    return $"Teacher scheduling conflict: {existing.Teacher?.FullName ?? "Selected teacher"} is already assigned to {existing.AcademicClass?.Name} ({existing.Section?.Name}) during {slotReason}.";
                }

                if (existing.AcademicClassId == candidate.AcademicClassId && existing.SectionId == candidate.SectionId)
                {
                    return $"Class/Section conflict: {existing.AcademicClass?.Name} – {existing.Section?.Name} already has {existing.Subject?.Name ?? "a subject"} scheduled during {slotReason}.";
                }

                if (!string.IsNullOrWhiteSpace(candidate.RoomNumber) &&
                    !string.IsNullOrWhiteSpace(existing.RoomNumber) &&
                    string.Equals(existing.RoomNumber.Trim(), candidate.RoomNumber.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    return $"Classroom conflict: Room '{candidate.RoomNumber.Trim()}' is already assigned to {existing.AcademicClass?.Name} ({existing.Section?.Name}) during {slotReason}.";
                }
            }

            return null;
        }

        public async Task<bool> CreateTimetableAsync(Timetable timetable)
        {
            _context.Timetables.Add(timetable);
            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> UpdateTimetableAsync(Timetable timetable)
        {
            var existing = await _context.Timetables.FindAsync(timetable.Id);
            if (existing == null) return false;

            existing.AcademicYearId = timetable.AcademicYearId;
            existing.AcademicClassId = timetable.AcademicClassId;
            existing.AcademicGroupId = timetable.AcademicGroupId;
            existing.SectionId = timetable.SectionId;
            existing.SubjectId = timetable.SubjectId;
            existing.TeacherId = timetable.TeacherId;
            existing.DayOfWeek = timetable.DayOfWeek;
            existing.PeriodNumber = timetable.PeriodNumber;
            existing.StartTime = timetable.StartTime;
            existing.EndTime = timetable.EndTime;
            existing.RoomNumber = timetable.RoomNumber;

            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<bool> DeleteTimetableAsync(int id)
        {
            var timetable = await _context.Timetables.FindAsync(id);
            if (timetable == null) return false;

            _context.Timetables.Remove(timetable);
            return await _context.SaveChangesAsync() > 0;
        }
    }
}