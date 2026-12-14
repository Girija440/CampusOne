using System.ComponentModel.DataAnnotations;
using System.Text.Encodings.Web;
using CampusOne.Interfaces;
using CampusOne.Models;
using Microsoft.AspNetCore.Identity;
using Resend;

namespace CampusOne.Services
{
    /// <summary>
    /// Dispatches Identity and transactional emails over HTTPS via the Resend API.
    /// </summary>
    public class EmailService : IEmailService, IEmailSender<ApplicationUser>
    {
        private const string DefaultFromEmail = "onboarding@resend.dev";
        private static readonly EmailAddressAttribute EmailValidator = new();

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

        public Task<bool> SendPasswordResetEmailAsync(
            string toEmail,
            string recipientName,
            string resetUrl,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(resetUrl))
            {
                _logger.LogWarning("Cannot send password reset email because reset URL is empty.");
                return Task.FromResult(false);
            }

            var plainName = FormatRecipientName(recipientName);
            var safeName = HtmlEncoder.Default.Encode(plainName);
            var safeUrl = HtmlEncoder.Default.Encode(resetUrl);

            var htmlBody = BuildEmailLayout(
                "Reset Your CampusOne Password",
                $"""
                <p style="margin:0 0 16px;line-height:1.5;">Hello {safeName},</p>
                <p style="margin:0 0 20px;line-height:1.5;">We received a request to reset the password for your CampusOne account. Click the button below to choose a new password:</p>
                <p style="margin:0 0 24px;">
                    <a href="{safeUrl}" style="display:inline-block;padding:12px 22px;background:#6546B8;color:#FFFFFF;text-decoration:none;border-radius:8px;font-weight:600;">Reset Password</a>
                </p>
                <p style="margin:0 0 8px;font-size:13px;color:#756D83;">This link expires in 30 minutes and can only be used once.</p>
                <p style="margin:0;font-size:13px;color:#756D83;">If you did not request a password reset, you can safely ignore this email.</p>
                """);

            var textBody =
                $"Hello {plainName},\n\nWe received a request to reset the password for your CampusOne account. Open the link below to choose a new password (valid for 30 minutes):\n{resetUrl}\n\nIf you did not request a password reset, you can safely ignore this email.";

            return SendEmailCoreAsync(
                toEmail,
                "CampusOne — Reset Your Password",
                htmlBody,
                textBody,
                "password reset link",
                cancellationToken);
        }

        public Task<bool> SendEmailConfirmationAsync(
            string toEmail,
            string recipientName,
            string confirmationUrl,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(confirmationUrl))
            {
                _logger.LogWarning("Cannot send email confirmation because confirmation URL is empty.");
                return Task.FromResult(false);
            }

            var plainName = FormatRecipientName(recipientName);
            var safeName = HtmlEncoder.Default.Encode(plainName);
            var safeUrl = HtmlEncoder.Default.Encode(confirmationUrl);

            var htmlBody = BuildEmailLayout(
                "Confirm Your CampusOne Email",
                $"""
                <p style="margin:0 0 16px;line-height:1.5;">Hello {safeName},</p>
                <p style="margin:0 0 20px;line-height:1.5;">Please confirm your email address to activate your CampusOne account:</p>
                <p style="margin:0 0 24px;">
                    <a href="{safeUrl}" style="display:inline-block;padding:12px 22px;background:#6546B8;color:#FFFFFF;text-decoration:none;border-radius:8px;font-weight:600;">Confirm Email</a>
                </p>
                <p style="margin:0;font-size:13px;color:#756D83;">If you did not create a CampusOne account, you can safely ignore this email.</p>
                """);

            var textBody =
                $"Hello {plainName},\n\nPlease confirm your CampusOne email address using the link below:\n{confirmationUrl}\n\nIf you did not create an account, you can safely ignore this email.";

            return SendEmailCoreAsync(
                toEmail,
                "CampusOne — Confirm Your Email",
                htmlBody,
                textBody,
                "email confirmation",
                cancellationToken);
        }

        public Task<bool> SendPasswordResetCodeEmailAsync(
            string toEmail,
            string recipientName,
            string resetCode,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(resetCode))
            {
                _logger.LogWarning("Cannot send password reset code email because code is empty.");
                return Task.FromResult(false);
            }

            var plainName = FormatRecipientName(recipientName);
            var safeName = HtmlEncoder.Default.Encode(plainName);
            var safeCode = HtmlEncoder.Default.Encode(resetCode.Trim());

            var htmlBody = BuildEmailLayout(
                "Your CampusOne Password Reset Code",
                $"""
                <p style="margin:0 0 16px;line-height:1.5;">Hello {safeName},</p>
                <p style="margin:0 0 16px;line-height:1.5;">Use the verification code below to reset your CampusOne password:</p>
                <p style="margin:0 0 20px;font-size:20px;font-weight:700;letter-spacing:2px;color:#17132B;">{safeCode}</p>
                <p style="margin:0;font-size:13px;color:#756D83;">If you did not request a password reset, you can safely ignore this email.</p>
                """);

            var textBody =
                $"Hello {plainName},\n\nYour CampusOne password reset code is: {resetCode.Trim()}\n\nIf you did not request a password reset, you can safely ignore this email.";

            return SendEmailCoreAsync(
                toEmail,
                "CampusOne — Password Reset Code",
                htmlBody,
                textBody,
                "password reset code",
                cancellationToken);
        }

        public Task<bool> SendTransactionalEmailAsync(
            string toEmail,
            string subject,
            string htmlBody,
            string? textBody = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(htmlBody))
            {
                _logger.LogWarning("Cannot send transactional email because subject or body is empty.");
                return Task.FromResult(false);
            }

            return SendEmailCoreAsync(
                toEmail,
                subject.Trim(),
                htmlBody,
                textBody ?? string.Empty,
                "transactional email",
                cancellationToken);
        }

        // ASP.NET Core Identity IEmailSender<ApplicationUser> integration
        public Task SendConfirmationLinkAsync(ApplicationUser user, string email, string confirmationLink)
            => SendEmailConfirmationAsync(email, user.FullName, confirmationLink);

        public Task SendPasswordResetLinkAsync(ApplicationUser user, string email, string resetLink)
            => SendPasswordResetEmailAsync(email, user.FullName, resetLink);

        public Task SendPasswordResetCodeAsync(ApplicationUser user, string email, string resetCode)
            => SendPasswordResetCodeEmailAsync(email, user.FullName, resetCode);

        private async Task<bool> SendEmailCoreAsync(
            string toEmail,
            string subject,
            string htmlBody,
            string textBody,
            string operationName,
            CancellationToken cancellationToken)
        {
            var trimmedTo = toEmail?.Trim() ?? string.Empty;
            if (!IsValidEmailAddress(trimmedTo))
            {
                _logger.LogWarning("Cannot dispatch {OperationName} email because recipient address is missing or invalid.", operationName);
                return false;
            }

            var apiKey = _configuration["RESEND_API_KEY"]?.Trim();
            if (string.IsNullOrWhiteSpace(apiKey))
            {
                _logger.LogWarning("RESEND_API_KEY is not configured. {OperationName} email was not sent.", operationName);
                return false;
            }

            var configuredFromEmail = _configuration["EmailSettings:FromEmail"]?.Trim();
            var fromEmail = string.IsNullOrWhiteSpace(configuredFromEmail) ? DefaultFromEmail : configuredFromEmail;
            if (!IsValidEmailAddress(fromEmail))
            {
                _logger.LogWarning("EmailSettings:FromEmail is invalid. {OperationName} email was not sent.", operationName);
                return false;
            }

            var configuredFromName = _configuration["EmailSettings:FromName"]?.Trim();
            var fromName = (string.IsNullOrWhiteSpace(configuredFromName) ? "CampusOne" : configuredFromName)
                .Replace("\r", string.Empty)
                .Replace("\n", string.Empty)
                .Replace("<", string.Empty)
                .Replace(">", string.Empty)
                .Trim();

            var fromHeader = string.IsNullOrWhiteSpace(fromName)
                ? fromEmail
                : $"{fromName} <{fromEmail}>";

            var timeoutSeconds = Math.Clamp(_configuration.GetValue<int?>("EmailSettings:TimeoutSeconds") ?? 12, 3, 60);

            var message = new EmailMessage
            {
                From = fromHeader,
                Subject = subject,
                HtmlBody = htmlBody,
                TextBody = string.IsNullOrWhiteSpace(textBody) ? null : textBody
            };
            message.To.Add(trimmedTo);

            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            linkedCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

            try
            {
                var response = await _resend.EmailSendAsync(message, linkedCts.Token);
                if (response.Success)
                {
                    _logger.LogInformation("Dispatched {OperationName} email via Resend API (EmailId={EmailId}).", operationName, response.Content);
                    return true;
                }

                var apiError = response.Exception;
                _logger.LogError(
                    "Resend API rejected {OperationName} email (HttpStatus={HttpStatusCode}, Status={StatusCode}, ErrorType={ErrorType}, Detail={ErrorDetail}).",
                    operationName,
                    apiError?.StatusCode is { } sc ? (int)sc : null,
                    apiError?.StatusCode,
                    apiError?.ErrorType,
                    apiError?.Message);
                return false;
            }
            catch (ResendException ex)
            {
                _logger.LogError(
                    ex,
                    "Resend API exception dispatching {OperationName} email (HttpStatus={HttpStatusCode}, Status={StatusCode}, ErrorType={ErrorType}).",
                    operationName,
                    ex.StatusCode is { } sc ? (int)sc : null,
                    ex.StatusCode,
                    ex.ErrorType);
                return false;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning("Dispatch of {OperationName} email via Resend was cancelled by the caller.", operationName);
                return false;
            }
            catch (OperationCanceledException)
            {
                _logger.LogError("Resend API request timed out after {TimeoutSeconds}s while dispatching {OperationName} email.", timeoutSeconds, operationName);
                return false;
            }
            catch (HttpRequestException ex)
            {
                _logger.LogError(
                    ex,
                    "HTTP communication error sending {OperationName} email via Resend API (HttpStatus={HttpStatusCode}).",
                    operationName,
                    ex.StatusCode is { } sc ? (int)sc : null);
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected failure dispatching {OperationName} email via Resend API.", operationName);
                return false;
            }
        }

        private static bool IsValidEmailAddress(string email)
        {
            if (string.IsNullOrWhiteSpace(email) ||
                email.Contains('\r') ||
                email.Contains('\n') ||
                email.IndexOfAny(['<', '>', ';', ',']) >= 0)
            {
                return false;
            }

            return EmailValidator.IsValid(email);
        }

        private static string FormatRecipientName(string? recipientName)
            => string.IsNullOrWhiteSpace(recipientName) ? "CampusOne User" : recipientName.Trim();

        private static string BuildEmailLayout(string heading, string innerHtml) => $"""
            <div style="font-family:Inter,Segoe UI,Arial,sans-serif;max-width:560px;margin:0 auto;padding:24px;background:#F7F7FB;color:#241F30;">
                <div style="background:#FFFFFF;border:1px solid #EAE5F2;border-radius:12px;padding:28px;">
                    <h2 style="margin:0 0 12px;color:#17132B;">{HtmlEncoder.Default.Encode(heading)}</h2>
                    {innerHtml}
                </div>
            </div>
            """;
    }
}

