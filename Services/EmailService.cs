using System.Net.Mail;
using System.Text.Encodings.Web;
using CampusOne.Interfaces;
using Resend;

namespace CampusOne.Services
{
    public class EmailService : IEmailService
    {
        private const string DefaultFromEmail = "onboarding@resend.dev";
        private readonly IResend _resend;
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmailService> _logger;

        public EmailService(
            IResend resend,
            IConfiguration configuration,
            ILogger<EmailService> logger)
        {
            _resend = resend;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<bool> SendPasswordResetEmailAsync(
            string toEmail,
            string recipientName,
            string resetUrl,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(toEmail) || string.IsNullOrWhiteSpace(resetUrl))
            {
                _logger.LogWarning("Cannot send password reset email because recipient address or reset URL is empty.");
                return false;
            }

            var apiKey = _configuration["RESEND_API_KEY"]?.Trim();
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                _logger.LogWarning("RESEND_API_KEY is not configured. Password reset email was not sent.");
                return false;
            }

            var configuredFromEmail = _configuration["EmailSettings:FromEmail"]?.Trim();
            var fromEmail = string.IsNullOrWhiteSpace(configuredFromEmail) ? DefaultFromEmail : configuredFromEmail;
            var configuredFromName = _configuration["EmailSettings:FromName"]?.Trim();
            var fromName = (string.IsNullOrWhiteSpace(configuredFromName) ? "CampusOne" : configuredFromName)
                .Replace("\r", string.Empty)
                .Replace("\n", string.Empty)
                .Replace("<", string.Empty)
                .Replace(">", string.Empty)
                .Trim();

            var timeoutSeconds = Math.Clamp(_configuration.GetValue<int?>("EmailSettings:TimeoutSeconds") ?? 12, 3, 60);

            if (!MailAddress.TryCreate(fromEmail, out var fromAddress) ||
                !MailAddress.TryCreate(toEmail.Trim(), out var toAddress))
            {
                _logger.LogWarning("Invalid sender or recipient email address format during password reset email dispatch.");
                return false;
            }

            var plainName = string.IsNullOrWhiteSpace(recipientName) ? "CampusOne User" : recipientName.Trim();
            var safeName = HtmlEncoder.Default.Encode(plainName);
            var safeUrl = HtmlEncoder.Default.Encode(resetUrl);

            var fromHeader = string.IsNullOrWhiteSpace(fromName)
                ? fromAddress.Address
                : $"{fromName} <{fromAddress.Address}>";

            var message = new EmailMessage
            {
                From = fromHeader,
                Subject = "CampusOne — Reset Your Password",
                HtmlBody = $"""
                    <div style="font-family:Inter,Segoe UI,Arial,sans-serif;max-width:560px;margin:0 auto;padding:24px;background:#F7F7FB;color:#241F30;">
                        <div style="background:#FFFFFF;border:1px solid #EAE5F2;border-radius:12px;padding:28px;">
                            <h2 style="margin:0 0 12px;color:#17132B;">Reset Your CampusOne Password</h2>
                            <p style="margin:0 0 16px;line-height:1.5;">Hello {safeName},</p>
                            <p style="margin:0 0 20px;line-height:1.5;">We received a request to reset the password for your CampusOne account. Click the button below to choose a new password:</p>
                            <p style="margin:0 0 24px;">
                                <a href="{safeUrl}" style="display:inline-block;padding:12px 22px;background:#6546B8;color:#FFFFFF;text-decoration:none;border-radius:8px;font-weight:600;">Reset Password</a>
                            </p>
                            <p style="margin:0 0 8px;font-size:13px;color:#756D83;">This link expires in 30 minutes and can only be used once.</p>
                            <p style="margin:0;font-size:13px;color:#756D83;">If you did not request a password reset, you can safely ignore this email.</p>
                        </div>
                    </div>
                    """,
                TextBody = $"Hello {plainName},\n\nWe received a request to reset the password for your CampusOne account. Open the link below to choose a new password (valid for 30 minutes):\n{resetUrl}\n\nIf you did not request a password reset, you can safely ignore this email."
            };
            message.To.Add(toAddress.Address);

            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            linkedCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

            try
            {
                var response = await _resend.EmailSendAsync(message, linkedCts.Token);
                if (response.Success)
                {
                    _logger.LogInformation("Password reset email dispatched via Resend API (EmailId={EmailId}).", response.Content);
                    return true;
                }

                var apiError = response.Exception;
                _logger.LogError(
                    apiError,
                    "Resend API rejected password reset email (StatusCode={StatusCode}, ErrorType={ErrorType}).",
                    apiError?.StatusCode,
                    apiError?.ErrorType);
                return false;
            }
            catch (ResendException ex)
            {
                _logger.LogError(
                    ex,
                    "Resend API exception sending password reset email (StatusCode={StatusCode}, ErrorType={ErrorType}).",
                    ex.StatusCode,
                    ex.ErrorType);
                return false;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning("Password reset email dispatch via Resend was cancelled by the caller.");
                return false;
            }
            catch (OperationCanceledException)
            {
                _logger.LogError("Resend API request timed out after {TimeoutSeconds}s while dispatching password reset email.", timeoutSeconds);
                return false;
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(
                    ex,
                    "HTTP request error communicating with Resend API (StatusCode={StatusCode}).",
                    ex.StatusCode);
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected error dispatching password reset email via Resend API.");
                return false;
            }
        }
    }
}

