using System.Net;
using System.Net.Mail;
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
            var smtpHost = _configuration["EmailSettings:SmtpHost"];
            var smtpPort = _configuration.GetValue<int?>("EmailSettings:SmtpPort") ?? 587;
            var enableSsl = _configuration.GetValue<bool?>("EmailSettings:EnableSsl") ?? true;
            var senderEmail = _configuration["EmailSettings:SenderEmail"];
            var senderName = _configuration["EmailSettings:SenderName"] ?? "CampusOne";
            var username = _configuration["EmailSettings:Username"];
            var password = _configuration["EmailSettings:Password"];
            var pickupDirectory = _configuration["EmailSettings:PickupDirectory"];

            var usePickup = !string.IsNullOrWhiteSpace(pickupDirectory);
            if (!usePickup && (string.IsNullOrWhiteSpace(smtpHost) || string.IsNullOrWhiteSpace(senderEmail)))
            {
                _logger.LogWarning("EmailSettings SMTP host or sender email is not configured. Password reset email was not sent.");
                return false;
            }

            var effectiveSender = string.IsNullOrWhiteSpace(senderEmail) ? "noreply@campusone.local" : senderEmail.Trim();
            var safeName = HtmlEncoder.Default.Encode(string.IsNullOrWhiteSpace(recipientName) ? "CampusOne User" : recipientName.Trim());
            var safeUrl = HtmlEncoder.Default.Encode(resetUrl);

            using var message = new MailMessage
            {
                From = new MailAddress(effectiveSender, senderName),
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
            message.To.Add(new MailAddress(toEmail.Trim()));

            using var client = new SmtpClient();
            if (usePickup)
            {
                Directory.CreateDirectory(pickupDirectory!);
                client.DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory;
                client.PickupDirectoryLocation = pickupDirectory;
            }
            else
            {
                client.Host = smtpHost!.Trim();
                client.Port = smtpPort;
                client.EnableSsl = enableSsl;
                client.DeliveryMethod = SmtpDeliveryMethod.Network;
                if (!string.IsNullOrWhiteSpace(username) && !string.IsNullOrWhiteSpace(password))
                {
                    client.UseDefaultCredentials = false;
                    client.Credentials = new NetworkCredential(username.Trim(), password);
                }
            }

            try
            {
                await client.SendMailAsync(message);
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to dispatch password reset email via configured SMTP transport.");
                return false;
            }
        }
    }
}

