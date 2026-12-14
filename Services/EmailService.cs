using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using System.Text.Encodings.Web;
using CampusOne.Interfaces;

namespace CampusOne.Services
{
    public class EmailService : IEmailService
    {
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmailService> _logger;

        public EmailService(IConfiguration configuration, ILogger<EmailService> logger)
        {
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<bool> SendPasswordResetEmailAsync(string toEmail, string recipientName, string resetUrl)
        {
            if (string.IsNullOrWhiteSpace(toEmail) || string.IsNullOrWhiteSpace(resetUrl))
            {
                _logger.LogWarning("Cannot send password reset email because recipient address or reset URL is empty.");
                return false;
            }

            var smtpHost = _configuration["EmailSettings:SmtpHost"]?.Trim();
            var smtpPort = _configuration.GetValue<int?>("EmailSettings:SmtpPort") ?? 587;
            var enableSsl = _configuration.GetValue<bool?>("EmailSettings:EnableSsl") ?? true;
            var senderEmail = _configuration["EmailSettings:SenderEmail"]?.Trim();
            var senderName = _configuration["EmailSettings:SenderName"]?.Trim();
            if (string.IsNullOrWhiteSpace(senderName)) senderName = "CampusOne";
            var username = _configuration["EmailSettings:Username"]?.Trim();
            var password = _configuration["EmailSettings:Password"]?.Trim();
            var pickupDirectory = _configuration["EmailSettings:PickupDirectory"]?.Trim();
            var timeoutSeconds = Math.Clamp(_configuration.GetValue<int?>("EmailSettings:TimeoutSeconds") ?? 12, 3, 60);

            var usePickup = !string.IsNullOrWhiteSpace(pickupDirectory);
            if (!usePickup && (string.IsNullOrWhiteSpace(smtpHost) || string.IsNullOrWhiteSpace(senderEmail)))
            {
                _logger.LogWarning("EmailSettings SmtpHost or SenderEmail is missing. Password reset email was not sent.");
                return false;
            }

            if (!usePickup && (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(password)))
            {
                _logger.LogWarning("EmailSettings Username or Password is missing for SMTP host {SmtpHost}:{SmtpPort}. Password reset email was not sent.", smtpHost, smtpPort);
                return false;
            }

            if (!usePickup && smtpPort == 465)
            {
                _logger.LogWarning("Configured SmtpPort 465 uses implicit TLS, which System.Net.Mail.SmtpClient does not support. Use port 587 with EnableSsl=true (STARTTLS) for {SmtpHost}.", smtpHost);
            }

            var effectiveSender = string.IsNullOrWhiteSpace(senderEmail) ? "noreply@campusone.local" : senderEmail;
            if (!MailAddress.TryCreate(effectiveSender, out var fromAddress) ||
                !MailAddress.TryCreate(toEmail.Trim(), out var toAddress))
            {
                _logger.LogWarning("Invalid sender or recipient email address format during password reset email dispatch.");
                return false;
            }

            var safeName = HtmlEncoder.Default.Encode(string.IsNullOrWhiteSpace(recipientName) ? "CampusOne User" : recipientName.Trim());
            var safeUrl = HtmlEncoder.Default.Encode(resetUrl);

            using var message = new MailMessage
            {
                From = new MailAddress(fromAddress.Address, senderName),
                Subject = "CampusOne — Reset Your Password",
                IsBodyHtml = true,
                Body = $"""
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
                    """
            };
            message.To.Add(toAddress);

            using var client = new SmtpClient();
            if (usePickup)
            {
                Directory.CreateDirectory(pickupDirectory!);
                client.DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory;
                client.PickupDirectoryLocation = pickupDirectory;
            }
            else
            {
                client.Host = smtpHost!;
                client.Port = smtpPort;
                client.EnableSsl = enableSsl;
                client.DeliveryMethod = SmtpDeliveryMethod.Network;
                client.Timeout = timeoutSeconds * 1000;
                client.UseDefaultCredentials = false;
                client.Credentials = new NetworkCredential(username!, password!);
            }

            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));
            try
            {
                await client.SendMailAsync(message, cts.Token).WaitAsync(cts.Token);
                _logger.LogInformation("Password reset email sent successfully via {Transport}.", usePickup ? "PickupDirectory" : $"{smtpHost}:{smtpPort}");
                return true;
            }
            catch (OperationCanceledException)
            {
                try { client.SendAsyncCancel(); } catch { }
                _logger.LogError(
                    "SMTP delivery timed out after {TimeoutSeconds}s connecting to {SmtpHost}:{SmtpPort} (EnableSsl={EnableSsl}). Verify outbound SMTP port connectivity and host firewall rules.",
                    timeoutSeconds, smtpHost, smtpPort, enableSsl);
                return false;
            }
            catch (SmtpException ex)
            {
                _logger.LogError(
                    ex,
                    "SMTP delivery failed with StatusCode {StatusCode} on {SmtpHost}:{SmtpPort} (EnableSsl={EnableSsl}). Verify SMTP credentials / Gmail App Password and network access.",
                    ex.StatusCode, smtpHost, smtpPort, enableSsl);
                return false;
            }
            catch (SocketException ex)
            {
                _logger.LogError(
                    ex,
                    "Network socket error ({SocketError}) connecting to {SmtpHost}:{SmtpPort}.",
                    ex.SocketErrorCode, smtpHost, smtpPort);
                return false;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unexpected failure dispatching password reset email via {SmtpHost}:{SmtpPort}.", smtpHost, smtpPort);
                return false;
            }
        }
    }
}

