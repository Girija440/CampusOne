using System.Data;
using CampusOne.Data;
using CampusOne.Interfaces;
using CampusOne.Models;
using Microsoft.EntityFrameworkCore;

namespace CampusOne.Services
{
    public class PaymentService : IPaymentService
    {
        private readonly ApplicationDbContext _context;

        public PaymentService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Payment>> GetAllPaymentsAsync()
        {
            return await _context.Payments
                .Include(p => p.StudentFee)
                    .ThenInclude(sf => sf!.Student)
                .OrderByDescending(p => p.PaymentDate)
                .ToListAsync();
        }

        public async Task<Payment?> GetPaymentByIdAsync(int id)
        {
            return await _context.Payments
                .Include(p => p.StudentFee)
                    .ThenInclude(sf => sf!.Student)
                .FirstOrDefaultAsync(p => p.Id == id);
        }

        public async Task<IEnumerable<Payment>> GetStudentPaymentsAsync(int studentId)
        {
            return await _context.Payments
                .Include(p => p.StudentFee)
                .Where(p => p.StudentFee != null &&
                            p.StudentFee.StudentId == studentId)
                .OrderByDescending(p => p.PaymentDate)
                .ToListAsync();
        }

        public async Task<bool> RecordPaymentAsync(Payment payment)
        {
            if (payment.Amount <= 0)
                return false;

            await using var transaction =
                await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            var studentFee = await _context.StudentFees
                .FirstOrDefaultAsync(sf => sf.Id == payment.StudentFeeId);

            if (studentFee == null)
            {
                await transaction.RollbackAsync();
                return false;
            }

            if (payment.Amount > studentFee.BalanceAmount)
            {
                await transaction.RollbackAsync();
                return false;
            }

            // Only completed/confirmed payments should update the fee balance or receive an official receipt number.
            if (!string.Equals(
                payment.PaymentStatus,
                "Completed",
                StringComparison.OrdinalIgnoreCase))
            {
                payment.ReceiptNumber = null;
                _context.Payments.Add(payment);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();
                return true;
            }

            if (string.IsNullOrWhiteSpace(payment.ReceiptNumber))
            {
                payment.ReceiptNumber = await GenerateNextReceiptNumberCoreAsync(payment.PaymentDate);
            }

            studentFee.PaidAmount += payment.Amount;
            studentFee.BalanceAmount =
                studentFee.TotalAmount - studentFee.PaidAmount;

            studentFee.Status = studentFee.BalanceAmount <= 0
                ? "Paid"
                : "PartiallyPaid";

            _context.Payments.Add(payment);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return true;
        }

        public async Task<string?> EnsureReceiptNumberAsync(int paymentId)
        {
            await using var transaction =
                await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            var payment = await _context.Payments.FirstOrDefaultAsync(p => p.Id == paymentId);
            if (payment == null || !string.Equals(payment.PaymentStatus, "Completed", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            if (!string.IsNullOrWhiteSpace(payment.ReceiptNumber))
            {
                await transaction.CommitAsync();
                return payment.ReceiptNumber;
            }

            payment.ReceiptNumber = await GenerateNextReceiptNumberCoreAsync(payment.PaymentDate);
            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            return payment.ReceiptNumber;
        }

        private async Task<string> GenerateNextReceiptNumberCoreAsync(DateTime paymentDateUtc)
        {
            var yearKey = (paymentDateUtc == default ? DateTime.UtcNow : paymentDateUtc).Year.ToString();
            var seq = await _context.PaymentSequences.FirstOrDefaultAsync(s => s.YearKey == yearKey);
            if (seq == null)
            {
                seq = new PaymentSequence { YearKey = yearKey, LastNumber = 0 };
                _context.PaymentSequences.Add(seq);
                await _context.SaveChangesAsync();
            }

            string candidate;
            do
            {
                seq.LastNumber += 1;
                candidate = $"CO-REC-{yearKey}-{seq.LastNumber:D5}";
            }
            while (await _context.Payments.AnyAsync(p => p.ReceiptNumber == candidate));

            await _context.SaveChangesAsync();
            return candidate;
        }
    }
}