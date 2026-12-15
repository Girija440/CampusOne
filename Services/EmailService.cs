using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using System.Text.Encodings.Web;
using CampusOne.Interfaces;
using CampusOne.Models;
using Microsoft.AspNetCore.Identity;

namespace CampusOne.Services
{
    /// <summary>
    /// Dispatches Identity and transactional emails using SMTP with STARTTLS.
    /// </summary>
    public class EmailService : IEmailService, IEmailSender<ApplicationUser>
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmailService> _logger;

        public EmailService(
            IConfiguration configuration,
            ILogger<EmailService> logger)
        {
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
            var smtpHost = _configuration["EmailSettings:SmtpHost"]?.Trim();
            var smtpPort = _configuration.GetValue<int?>("EmailSettings:SmtpPort") ?? 587;
            var enableSsl = _configuration.GetValue<bool?>("EmailSettings:EnableSsl") ?? true;
            var username = _configuration["EmailSettings:Username"]?.Trim();
            var password = _configuration["EmailSettings:Password"]?.Trim();
            var configuredSender = _configuration["EmailSettings:SenderEmail"]?.Trim();
            var senderEmail = string.IsNullOrWhiteSpace(configuredSender) ? username : configuredSender;
            var senderName = SanitizeDisplayName(_configuration["EmailSettings:SenderName"]);
            var timeoutSeconds = Math.Clamp(_configuration.GetValue<int?>("EmailSettings:TimeoutSeconds") ?? 15, 3, 60);

            if (string.IsNullOrWhiteSpace(smtpHost) || smtpPort <= 0 || smtpPort > 65535)
            {
                _logger.LogWarning("EmailSettings:SmtpHost or SmtpPort is missing or invalid. {OperationName} email was not sent.", operationName);
                return false;
            }

            if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password))
            {
                _logger.LogWarning("EmailSettings:Username or EmailSettings:Password is missing for {SmtpHost}:{SmtpPort}. {OperationName} email was not sent.", smtpHost, smtpPort, operationName);
                return false;
            }

            if (string.IsNullOrWhiteSpace(senderEmail) ||
                !MailAddress.TryCreate(senderEmail, out var fromAddress) ||
                !MailAddress.TryCreate(toEmail?.Trim(), out var toAddress))
            {
                _logger.LogWarning("Invalid sender or recipient email address while preparing {OperationName} email.", operationName);
                return false;
            }

            using var message = new MailMessage
            {
                From = new MailAddress(fromAddress.Address, senderName),
                Subject = subject,
                IsBodyHtml = true,
                Body = htmlBody
            };
            message.To.Add(toAddress);

            if (!string.IsNullOrWhiteSpace(textBody))
            {
                message.AlternateViews.Add(AlternateView.CreateAlternateViewFromString(textBody, null, "text/plain"));
            }

            using var client = new SmtpClient(smtpHost, smtpPort)
            {
                EnableSsl = enableSsl,
                DeliveryMethod = SmtpDeliveryMethod.Network,
                UseDefaultCredentials = false,
                Credentials = new NetworkCredential(username, password),
                Timeout = timeoutSeconds * 1000
            };

            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            linkedCts.CancelAfter(TimeSpan.FromSeconds(timeoutSeconds));

            try
            {
                await client.SendMailAsync(message, linkedCts.Token).WaitAsync(linkedCts.Token);
                _logger.LogInformation("Dispatched {OperationName} email via SMTP {SmtpHost}:{SmtpPort}.", operationName, smtpHost, smtpPort);
                return true;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                try { client.SendAsyncCancel(); } catch { }
                _logger.LogWarning("SMTP dispatch of {OperationName} email was cancelled by the caller.", operationName);
                return false;
            }
            catch (OperationCanceledException)
            {
                try { client.SendAsyncCancel(); } catch { }
                _logger.LogError("SMTP delivery timed out after {TimeoutSeconds}s connecting to {SmtpHost}:{SmtpPort}.", timeoutSeconds, smtpHost, smtpPort);
                return false;
            }
            catch (SmtpException ex)
            {
                _logger.LogError(
                    ex,
                    "SMTP error dispatching {OperationName} email via {SmtpHost}:{SmtpPort} (StatusCode={StatusCode}).",
                    operationName,
                    smtpHost,
                    smtpPort,
                    ex.StatusCode);
                return false;
            }
            catch (SocketException ex)
            {
                _logger.LogError(
                    ex,
                    "SMTP network socket error dispatching {OperationName} email via {SmtpHost}:{SmtpPort} (SocketError={SocketErrorCode}).",
                    operationName,
                    smtpHost,
                    smtpPort,
                    ex.SocketErrorCode);
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected failure dispatching {OperationName} email via {SmtpHost}:{SmtpPort}.", operationName, smtpHost, smtpPort);
                return false;
            }
        }

        private static string SanitizeDisplayName(string? name)
        {
            var cleaned = (string.IsNullOrWhiteSpace(name) ? "CampusOne" : name)
                .Replace("\r", string.Empty)
                .Replace("\n", string.Empty)
                .Replace("<", string.Empty)
                .Replace(">", string.Empty)
                .Trim();

            return string.IsNullOrWhiteSpace(cleaned) ? "CampusOne" : cleaned;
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

