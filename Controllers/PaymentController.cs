using System.Text;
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
    public class PaymentController : Controller
    {
        private readonly IPaymentService _paymentService;
        private readonly INotificationService _notificationService;
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public PaymentController(
            IPaymentService paymentService,
            INotificationService notificationService,
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager)
        {
            _paymentService = paymentService;
            _notificationService = notificationService;
            _context = context;
            _userManager = userManager;
        }

        [HttpGet]
        public async Task<IActionResult> History(
            string? search = null,
            string? receiptNumber = null,
            string? method = null,
            DateTime? dateFrom = null,
            DateTime? dateTo = null,
            int? studentId = null)
        {
            var items = await BuildScopedHistoryAsync(search, receiptNumber, method, dateFrom, dateTo, studentId);

            ViewBag.Search = search;
            ViewBag.ReceiptNumber = receiptNumber;
            ViewBag.Method = method;
            ViewBag.DateFrom = dateFrom?.ToString("yyyy-MM-dd");
            ViewBag.DateTo = dateTo?.ToString("yyyy-MM-dd");
            ViewBag.SelectedStudentId = studentId;
            ViewBag.TotalCollected = items
                .Where(p => string.Equals(p.PaymentStatus, "Completed", StringComparison.OrdinalIgnoreCase))
                .Sum(p => p.Amount);

            if (!User.IsInRole("Admin") && !User.IsInRole("Student"))
            {
                var accessibleIds = await GetAccessibleStudentIdsAsync();
                ViewBag.ParentChildren = await _context.Students
                    .Include(s => s.AcademicClass)
                    .Where(s => accessibleIds.Contains(s.Id))
                    .OrderBy(s => s.FirstName)
                    .ToListAsync();
            }

            return View("Index", items);
        }

        [HttpGet]
        public async Task<IActionResult> ExportCsv(
            string? search = null,
            string? receiptNumber = null,
            string? method = null,
            DateTime? dateFrom = null,
            DateTime? dateTo = null,
            int? studentId = null)
        {
            var items = await BuildScopedHistoryAsync(search, receiptNumber, method, dateFrom, dateTo, studentId);
            var sb = new StringBuilder();
            sb.AppendLine("ReceiptNumber,TransactionReference,StudentName,AdmissionNumber,Standard,FeeDescription,Amount,Method,PaymentDate,Status,Notes");

            foreach (var p in items)
            {
                sb.AppendLine(
                    $"{Csv(p.ReceiptNumber ?? "-")},{Csv(p.TransactionReference)},{Csv(p.StudentName)},{Csv(p.StudentAdmissionNumber)},{Csv(p.ClassName)},{Csv(p.FeeName)},{p.Amount:0.00},{Csv(p.PaymentMethod)},{p.PaymentDate.ToLocalTime():yyyy-MM-dd HH:mm},{Csv(p.PaymentStatus)},{Csv(p.Notes)}");
            }

            var preamble = Encoding.UTF8.GetPreamble();
            var bytes = Encoding.UTF8.GetBytes(sb.ToString());
            var payload = new byte[preamble.Length + bytes.Length];
            Buffer.BlockCopy(preamble, 0, payload, 0, preamble.Length);
            Buffer.BlockCopy(bytes, 0, payload, preamble.Length, bytes.Length);

            return File(payload, "text/csv; charset=utf-8", $"CampusOne_Payments_{DateTime.Now:yyyyMMdd_HHmm}.csv");
        }

        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Record(int? studentFeeId)
        {
            var openFees = await _context.StudentFees
                .Include(sf => sf.Student)
                .Include(sf => sf.FeeStructure)
                .Where(sf => sf.BalanceAmount > 0)
                .OrderBy(sf => sf.DueDate)
                .ToListAsync();

            ViewBag.OpenStudentFees = openFees;
            var selected = openFees.FirstOrDefault(sf => sf.Id == studentFeeId);

            return View(new PaymentViewModel
            {
                StudentFeeId = selected?.Id ?? 0,
                Amount = selected?.BalanceAmount ?? 0m,
                PaymentMethod = "Cash (Verified Office Receipt)",
                PaymentStatus = "Completed",
                PaymentDate = DateTime.Now
            });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Record(PaymentViewModel model)
        {
            var fee = await _context.StudentFees
                .Include(sf => sf.Student)
                    .ThenInclude(s => s!.StudentParents)
                        .ThenInclude(sp => sp.Parent)
                .Include(sf => sf.FeeStructure)
                .FirstOrDefaultAsync(sf => sf.Id == model.StudentFeeId);

            if (fee == null)
            {
                ModelState.AddModelError(nameof(model.StudentFeeId), "Please select a valid student fee balance.");
            }
            else if (model.Amount <= 0 || model.Amount > fee.BalanceAmount)
            {
                ModelState.AddModelError(nameof(model.Amount), $"Amount must be greater than 0 and not exceed remaining balance (₹{fee.BalanceAmount:N2}).");
            }

            if (!ModelState.IsValid)
            {
                ViewBag.OpenStudentFees = await _context.StudentFees
                    .Include(sf => sf.Student)
                    .Include(sf => sf.FeeStructure)
                    .Where(sf => sf.BalanceAmount > 0)
                    .ToListAsync();
                return View(model);
            }

            var reference = string.IsNullOrWhiteSpace(model.TransactionReference)
                ? $"REF-{DateTime.UtcNow:yyyyMMddHHmmss}-{Random.Shared.Next(100, 999)}"
                : model.TransactionReference.Trim();

            var payment = new Payment
            {
                StudentFeeId = model.StudentFeeId,
                Amount = model.Amount,
                PaymentMethod = model.PaymentMethod.Trim(),
                TransactionReference = reference,
                PaymentStatus = "Completed",
                PaymentDate = DateTime.UtcNow,
                Notes = string.IsNullOrWhiteSpace(model.Notes) ? null : model.Notes.Trim(),
                RecordedByUserId = _userManager.GetUserId(User)
            };

            var ok = await _paymentService.RecordPaymentAsync(payment);
            if (!ok)
            {
                ModelState.AddModelError(string.Empty, "Unable to record payment. Please check remaining balance.");
                ViewBag.OpenStudentFees = await _context.StudentFees
                    .Include(sf => sf.Student)
                    .Include(sf => sf.FeeStructure)
                    .Where(sf => sf.BalanceAmount > 0)
                    .ToListAsync();
                return View(model);
            }

            // Notify student & linked parents via centralized notification service
            var recipients = new HashSet<string>();
            if (!string.IsNullOrWhiteSpace(fee?.Student?.UserId))
                recipients.Add(fee.Student.UserId);
            if (fee?.Student?.StudentParents != null)
            {
                foreach (var sp in fee.Student.StudentParents)
                {
                    if (!string.IsNullOrWhiteSpace(sp.Parent?.UserId))
                        recipients.Add(sp.Parent.UserId);
                }
            }

            if (recipients.Any())
            {
                var receiptDisplay = payment.ReceiptNumber ?? reference;
                await _notificationService.SendBulkNotificationsAsync(
                    recipients,
                    $"Fee Receipt Generated ({receiptDisplay})",
                    $"Payment of ₹{payment.Amount:N2} recorded for {fee?.Student?.FirstName} {fee?.Student?.LastName} ({fee?.FeeStructure?.FeeName}).",
                    "Payment",
                    $"/Payment/Receipt/{payment.Id}",
                    _userManager.GetUserId(User));
            }

            TempData["SuccessMessage"] = $"Payment ₹{payment.Amount:N2} recorded (Receipt: {payment.ReceiptNumber ?? reference}).";
            return RedirectToAction(nameof(Receipt), new { id = payment.Id });
        }

        [HttpGet]
        public async Task<IActionResult> Receipt(int id)
        {
            var payment = await _context.Payments
                .Include(p => p.StudentFee)
                    .ThenInclude(sf => sf!.Student)
                        .ThenInclude(s => s!.AcademicClass)
                .Include(p => p.StudentFee)
                    .ThenInclude(sf => sf!.Student)
                        .ThenInclude(s => s!.Section)
                .Include(p => p.StudentFee)
                    .ThenInclude(sf => sf!.FeeStructure)
                .FirstOrDefaultAsync(p => p.Id == id);

            if (payment == null) return NotFound();

            if (!User.IsInRole("Admin"))
            {
                var accessibleIds = await GetAccessibleStudentIdsAsync();
                if (payment.StudentFee == null || !accessibleIds.Contains(payment.StudentFee.StudentId))
                {
                    return Forbid();
                }
            }

            if (!string.Equals(payment.PaymentStatus, "Completed", StringComparison.OrdinalIgnoreCase))
            {
                TempData["ErrorMessage"] = "Official receipts are only generated for Completed payments.";
                return RedirectToAction(nameof(History));
            }

            if (string.IsNullOrWhiteSpace(payment.ReceiptNumber))
            {
                payment.ReceiptNumber = await _paymentService.EnsureReceiptNumberAsync(payment.Id);
            }

            if (!string.IsNullOrWhiteSpace(payment.RecordedByUserId))
            {
                var recorder = await _userManager.FindByIdAsync(payment.RecordedByUserId);
                ViewBag.RecordedByName = recorder?.FullName ?? recorder?.Email ?? "Accounts Office";
            }

            return View(payment);
        }

        private async Task<List<PaymentViewModel>> BuildScopedHistoryAsync(
            string? search,
            string? receiptNumber,
            string? method,
            DateTime? dateFrom,
            DateTime? dateTo,
            int? studentId)
        {
            var query = _context.Payments
                .Include(p => p.StudentFee)
                    .ThenInclude(sf => sf!.Student)
                        .ThenInclude(s => s!.AcademicClass)
                .Include(p => p.StudentFee)
                    .ThenInclude(sf => sf!.Student)
                        .ThenInclude(s => s!.StudentParents)
                            .ThenInclude(sp => sp.Parent)
                .Include(p => p.StudentFee)
                    .ThenInclude(sf => sf!.FeeStructure)
                .AsQueryable();

            if (!User.IsInRole("Admin"))
            {
                var accessibleStudentIds = await GetAccessibleStudentIdsAsync();
                if (studentId.HasValue && accessibleStudentIds.Contains(studentId.Value))
                    accessibleStudentIds = new List<int> { studentId.Value };

                query = query.Where(p => p.StudentFee != null && accessibleStudentIds.Contains(p.StudentFee.StudentId));
            }
            else if (studentId.HasValue && studentId.Value > 0)
            {
                query = query.Where(p => p.StudentFee != null && p.StudentFee.StudentId == studentId.Value);
            }

            if (dateFrom.HasValue)
            {
                var start = dateFrom.Value.Date;
                query = query.Where(p => p.PaymentDate >= start);
            }

            if (dateTo.HasValue)
            {
                var endExclusive = dateTo.Value.Date.AddDays(1);
                query = query.Where(p => p.PaymentDate < endExclusive);
            }

            if (!string.IsNullOrWhiteSpace(method))
            {
                var m = method.Trim();
                query = query.Where(p => p.PaymentMethod.Contains(m));
            }

            if (!string.IsNullOrWhiteSpace(receiptNumber))
            {
                var rn = receiptNumber.Trim();
                query = query.Where(p => (p.ReceiptNumber != null && p.ReceiptNumber.Contains(rn)) || p.TransactionReference.Contains(rn));
            }

            var payments = await query.OrderByDescending(p => p.PaymentDate).ToListAsync();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var q = search.Trim();
                payments = payments.Where(p =>
                {
                    var st = p.StudentFee?.Student;
                    var fullName = st != null ? $"{st.FirstName} {st.LastName}" : "";
                    return fullName.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || (st?.AdmissionNumber?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                        || (p.ReceiptNumber?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                        || p.TransactionReference.Contains(q, StringComparison.OrdinalIgnoreCase)
                        || (p.StudentFee?.FeeStructure?.FeeName?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false);
                }).ToList();
            }

            return payments.Select(p => new PaymentViewModel
            {
                Id = p.Id,
                StudentFeeId = p.StudentFeeId,
                StudentId = p.StudentFee?.StudentId ?? 0,
                Amount = p.Amount,
                PaymentMethod = p.PaymentMethod,
                TransactionReference = p.TransactionReference,
                ReceiptNumber = p.ReceiptNumber,
                PaymentStatus = p.PaymentStatus,
                PaymentDate = p.PaymentDate,
                Notes = p.Notes,
                StudentName = p.StudentFee?.Student != null
                    ? $"{p.StudentFee.Student.FirstName} {p.StudentFee.Student.LastName}"
                    : "-",
                StudentAdmissionNumber = p.StudentFee?.Student?.AdmissionNumber ?? "-",
                ClassName = p.StudentFee?.Student?.AcademicClass?.Name ?? "-",
                FeeName = p.StudentFee?.FeeStructure?.FeeName ?? "-"
            }).ToList();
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

        private static string Csv(string? input)
        {
            var val = (input ?? string.Empty).Replace("\r", " ").Replace("\n", " ");
            var trimmed = val.TrimStart();
            if (trimmed.StartsWith('=') || trimmed.StartsWith('+') || trimmed.StartsWith('-') || trimmed.StartsWith('@') || trimmed.StartsWith('\t'))
            {
                val = "'" + val;
            }
            return $"\"{val.Replace("\"", "\"\"")}\"";
        }
    }
}
