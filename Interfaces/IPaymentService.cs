using CampusOne.Models;

namespace CampusOne.Interfaces
{
    public interface IPaymentService
    {
        Task<IEnumerable<Payment>> GetAllPaymentsAsync();

        Task<Payment?> GetPaymentByIdAsync(int id);

        Task<IEnumerable<Payment>> GetStudentPaymentsAsync(int studentId);

        Task<bool> RecordPaymentAsync(Payment payment);

        Task<string?> EnsureReceiptNumberAsync(int paymentId);
    }
}
