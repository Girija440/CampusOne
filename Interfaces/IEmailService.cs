namespace CampusOne.Interfaces
{
    public interface IEmailService
    {
        Task<bool> SendPasswordResetEmailAsync(
            string toEmail,
            string recipientName,
            string resetUrl,
            CancellationToken cancellationToken = default);
    }
}

