using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using CampusOne.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Controllers
{
    [Authorize(Roles = "Admin,Parent,Student")]
    public class FeeController : Controller
    {
        private readonly IFeeService _feeService;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public FeeController(
            IFeeService feeService,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _feeService = feeService;
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            if (User.IsInRole("Admin"))
            {
                var fees = await _context.FeeStructures
                    .Include(f => f.AcademicYear)
                    .Include(f => f.AcademicClass)
                    .OrderByDescending(f => f.DueDate)
                    .ToListAsync();

                ViewBag.AcademicClasses = await _context.AcademicClasses.OrderBy(c => c.Name).ToListAsync();
                ViewBag.Students = await _context.Students.Where(s => s.IsActive).OrderBy(s => s.FirstName).ToListAsync();
                return View(fees);
            }

            // Parent or Student: show linked StudentFees directly
            var studentIds = await GetAccessibleStudentIdsAsync();
            var studentFees = await _context.StudentFees
                .Include(sf => sf.Student)
                    .ThenInclude(s => s!.AcademicClass)
                .Include(sf => sf.FeeStructure)
                .Where(sf => studentIds.Contains(sf.StudentId))
                .OrderByDescending(sf => sf.DueDate)
                .ToListAsync();

            return View("MyFees", studentFees);
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Create()
        {
            await PopulateLookupsAsync();
            return View(new FeeViewModel
            {
                DueDate = DateTime.Today.AddMonths(1),
                IsActive = true
            });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(FeeViewModel model)
        {
            if (!ModelState.IsValid)
            {
                await PopulateLookupsAsync();
                return View(model);
            }

            var fee = new FeeStructure
            {
                FeeName = model.FeeName.Trim(),
                AcademicYearId = model.AcademicYearId,
                AcademicClassId = model.AcademicClassId,
                Amount = model.Amount,
                DueDate = model.DueDate,
                Description = string.IsNullOrWhiteSpace(model.Description) ? null : model.Description.Trim(),
                IsActive = model.IsActive
            };

            await _feeService.CreateFeeStructureAsync(fee);
            TempData["SuccessMessage"] = $"Fee structure '{fee.FeeName}' (₹{fee.Amount:N2}) saved.";
            return RedirectToAction(nameof(Index));
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignToClass(int feeStructureId)
        {
            var fee = await _context.FeeStructures.FindAsync(feeStructureId);
            if (fee == null) return NotFound();

            var students = await _context.Students
                .Where(s => s.IsActive && s.AcademicClassId == fee.AcademicClassId)
                .ToListAsync();

            if (!students.Any())
            {
                TempData["ErrorMessage"] = "No active students enrolled in this fee structure's class.";
                return RedirectToAction(nameof(Index));
            }

            var existingIds = await _context.StudentFees
                .Where(sf => sf.FeeStructureId == fee.Id)
                .Select(sf => sf.StudentId)
                .ToListAsync();

            int createdCount = 0;
            foreach (var student in students)
            {
                if (existingIds.Contains(student.Id)) continue;

                _context.StudentFees.Add(new StudentFee
                {
                    StudentId = student.Id,
                    FeeStructureId = fee.Id,
                    TotalAmount = fee.Amount,
                    PaidAmount = 0m,
                    BalanceAmount = fee.Amount,
                    DueDate = fee.DueDate,
                    Status = "Pending"
                });
                createdCount++;
            }

            await _context.SaveChangesAsync();
            TempData["SuccessMessage"] = createdCount > 0
                ? $"Assigned '{fee.FeeName}' to {createdCount} student(s)."
                : "All active students in this class already have this fee assigned.";
            return RedirectToAction(nameof(PendingPayments));
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AssignToStudent(int feeStructureId, int studentId)
        {
            var fee = await _context.FeeStructures.FindAsync(feeStructureId);
            var student = await _context.Students.FindAsync(studentId);
            if (fee == null || student == null)
            {
                TempData["ErrorMessage"] = "Select a valid fee structure and student.";
                return RedirectToAction(nameof(Index));
            }

            var alreadyAssigned = await _context.StudentFees
                .AnyAsync(sf => sf.FeeStructureId == fee.Id && sf.StudentId == student.Id);
            if (alreadyAssigned)
            {
                TempData["ErrorMessage"] = $"{student.FirstName} {student.LastName} already has '{fee.FeeName}' assigned.";
                return RedirectToAction(nameof(Index));
            }

            _context.StudentFees.Add(new StudentFee
            {
                StudentId = student.Id,
                FeeStructureId = fee.Id,
                TotalAmount = fee.Amount,
                PaidAmount = 0m,
                BalanceAmount = fee.Amount,
                DueDate = fee.DueDate,
                Status = "Pending"
            });
            await _context.SaveChangesAsync();

            TempData["SuccessMessage"] = $"Assigned '{fee.FeeName}' to {student.FirstName} {student.LastName}.";
            return RedirectToAction(nameof(StudentFees), new { id = student.Id });
        }

        [HttpGet]
        public async Task<IActionResult> StudentFees(int id)
        {
            if (!User.IsInRole("Admin"))
            {
                var accessible = await GetAccessibleStudentIdsAsync();
                if (!accessible.Contains(id)) return Forbid();
            }

            var student = await _context.Students
                .Include(s => s.AcademicClass)
                .Include(s => s.Section)
                .FirstOrDefaultAsync(s => s.Id == id);
            if (student == null) return NotFound();

            var studentFees = await _context.StudentFees
                .Include(sf => sf.FeeStructure)
                .Include(sf => sf.Payments)
                .Where(sf => sf.StudentId == id)
                .OrderByDescending(sf => sf.DueDate)
                .ToListAsync();

            ViewBag.Student = student;
            return View(studentFees);
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> PendingPayments()
        {
            var pending = await _context.StudentFees
                .Include(sf => sf.Student)
                    .ThenInclude(s => s!.AcademicClass)
                .Include(sf => sf.FeeStructure)
                .Where(sf => sf.BalanceAmount > 0)
                .OrderBy(sf => sf.DueDate)
                .ToListAsync();

            return View(pending);
        }

        private async Task<List<int>> GetAccessibleStudentIdsAsync()
        {
            var userId = _userManager.GetUserId(User);
            var email = User.Identity?.Name;

            if (User.IsInRole("Student"))
            {
                return await _context.Students
                    .Where(s => s.UserId == userId || (email != null && s.Email == email))
                    .Select(s => s.Id)
                    .ToListAsync();
            }

            var parent = await _context.Parents
                .Include(p => p.StudentParents)
                .FirstOrDefaultAsync(p => p.UserId == userId || (email != null && p.Email == email));

            return parent?.StudentParents.Select(sp => sp.StudentId).ToList() ?? new List<int>();
        }

        private async Task PopulateLookupsAsync()
        {
            ViewBag.AcademicYears = await _context.AcademicYears.OrderByDescending(y => y.StartDate).ToListAsync();
            ViewBag.Classes = await _context.AcademicClasses.OrderBy(c => c.Name).ToListAsync();
        }
    }
}
