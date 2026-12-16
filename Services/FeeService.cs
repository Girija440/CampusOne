using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Services
{
    public class FeeService : IFeeService
    {
        private readonly ApplicationDbContext _context;

        public FeeService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<FeeStructure>> GetAllFeeStructuresAsync()
        {
            return await _context.FeeStructures
                .Include(f => f.AcademicYear)
                .Include(f => f.AcademicClass)
                .ToListAsync();
        }

        public async Task<FeeStructure?> GetFeeStructureByIdAsync(int id)
        {
            return await _context.FeeStructures
                .Include(f => f.AcademicYear)
                .Include(f => f.AcademicClass)
                .FirstOrDefaultAsync(f => f.Id == id);
        }

        public async Task<bool> CreateFeeStructureAsync(FeeStructure feeStructure)
        {
            _context.FeeStructures.Add(feeStructure);

            return await _context.SaveChangesAsync() > 0;
        }

        public async Task<IEnumerable<StudentFee>> GetStudentFeesAsync(
            int studentId)
        {
            return await _context.StudentFees
                .Include(sf => sf.FeeStructure)
                .Include(sf => sf.Payments)
                .Where(sf => sf.StudentId == studentId)
                .OrderByDescending(sf => sf.DueDate)
                .ToListAsync();
        }

        public async Task<bool> AssignFeeAsync(StudentFee studentFee)
        {
            if (studentFee.TotalAmount <= 0 || studentFee.PaidAmount < 0 || studentFee.PaidAmount > studentFee.TotalAmount)
            {
                return false;
            }

            studentFee.BalanceAmount =
                studentFee.TotalAmount - studentFee.PaidAmount;

            _context.StudentFees.Add(studentFee);

            return await _context.SaveChangesAsync() > 0;
        }
    }
}