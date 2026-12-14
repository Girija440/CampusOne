namespace CampusOne.Interfaces
{
    public interface IEmailService
    {
        Task<bool> SendPasswordResetEmailAsync(
            string toEmail,
            string recipientName,
            string resetUrl,
            CancellationToken cancellationToken = default);

        Task<bool> SendEmailConfirmationAsync(
            string toEmail,
            string recipientName,
            string confirmationUrl,
            CancellationToken cancellationToken = default);

        Task<bool> SendPasswordResetCodeEmailAsync(
            string toEmail,
            string recipientName,
            string resetCode,
            CancellationToken cancellationToken = default);

        Task<bool> SendTransactionalEmailAsync(
            string toEmail,
            string subject,
            string htmlBody,
            string? textBody = null,
            CancellationToken cancellationToken = default);
    }
}

