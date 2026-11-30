using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using MimeKit;
using KYC_eInvoiceHub.Business.Interfaces;

namespace KYC_eInvoiceHub.Business.Services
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

        public async Task<bool> SendCredentialsEmailAsync(string toEmail, string supplierCode, string temporaryPassword)
        {
            if (string.IsNullOrWhiteSpace(toEmail))
            {
                return false;
            }

            var smtpHost = _configuration["Email:Smtp:Host"];
            var portString = _configuration["Email:Smtp:Port"];
            int port = int.TryParse(portString, out var p) ? p : 587;
            var userName = _configuration["Email:Smtp:UserName"];
            var password = _configuration["Email:Smtp:Password"];
            var useSsl = _configuration.GetValue<bool>("Email:Smtp:UseSsl");
            var senderEmail = _configuration["Email:Smtp:SenderEmail"] ?? "no-reply@safarihypermarket.ae";
            var senderName = _configuration["Email:Smtp:SenderName"] ?? "Safari Hypermarket LLC - Supplier KYC";
            var baseUrl = _configuration["SupplierPortal:BaseUrl"] ?? "http://localhost:5173";

            // If SMTP is not configured, log info and return false without failing caller
            if (string.IsNullOrWhiteSpace(smtpHost))
            {
                _logger.LogInformation("SMTP Host not configured. Skipping credentials email dispatch for supplier {SupplierCode}.", supplierCode);
                return false;
            }

            try
            {
                var message = new MimeMessage();
                message.From.Add(new MailboxAddress(senderName, senderEmail));
                message.To.Add(new MailboxAddress(supplierCode, toEmail));
                message.Subject = "Your Safari Hypermarket Supplier Portal Credentials";

                var bodyBuilder = new BodyBuilder
                {
                    HtmlBody = $@"
                        <div style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto; padding: 20px; border: 1px solid #e0e0e0; border-radius: 8px;'>
                            <h2 style='color: #0b4f6c; margin-bottom: 20px;'>Safari Hypermarket LLC - SupplierKYC Connect</h2>
                            <p>Dear Supplier,</p>
                            <p>An account has been created for you on the Safari Hypermarket Supplier KYC & UAE e-Invoicing Data Collection Portal.</p>
                            <div style='background-color: #f7f9fa; padding: 15px; border-radius: 6px; margin: 20px 0;'>
                                <p style='margin: 5px 0;'><strong>Portal URL:</strong> <a href='{baseUrl}/supplier/login'>{baseUrl}/supplier/login</a></p>
                                <p style='margin: 5px 0;'><strong>Supplier ID:</strong> {supplierCode}</p>
                                <p style='margin: 5px 0;'><strong>Temporary Password:</strong> <span style='font-family: monospace; font-size: 16px; background: #e2e8f0; padding: 2px 6px; border-radius: 4px;'>{temporaryPassword}</span></p>
                            </div>
                            <p style='color: #c53030;'><strong>Security Notice:</strong> You are required to change your temporary password upon your first sign in.</p>
                            <p>If you have any questions, please contact the Safari Hypermarket Procurement Team.</p>
                            <hr style='border: none; border-top: 1px solid #eee; margin: 20px 0;' />
                            <p style='font-size: 12px; color: #718096;'>This is an automated notification. Please do not reply directly to this email.</p>
                        </div>",
                    TextBody = $@"Safari Hypermarket LLC - SupplierKYC Connect

Dear Supplier,

An account has been created for you on the Safari Hypermarket Supplier KYC & UAE e-Invoicing Data Collection Portal.

Portal URL: {baseUrl}/supplier/login
Supplier ID: {supplierCode}
Temporary Password: {temporaryPassword}

Security Notice: You are required to change your temporary password upon your first sign in.

If you have any questions, please contact the Safari Hypermarket Procurement Team."
                };

                message.Body = bodyBuilder.ToMessageBody();

                using var client = new SmtpClient();
                client.ServerCertificateValidationCallback = (s, c, h, e) => true;

                var secureSocketOptions = useSsl ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTlsWhenAvailable;
                await client.ConnectAsync(smtpHost, port, secureSocketOptions);

                if (!string.IsNullOrWhiteSpace(userName) && !string.IsNullOrWhiteSpace(password))
                {
                    await client.AuthenticateAsync(userName, password);
                }

                await client.SendAsync(message);
                await client.DisconnectAsync(true);

                _logger.LogInformation("Credentials email successfully sent to {ToEmail} for supplier {SupplierCode}.", toEmail, supplierCode);
                return true;
            }
            catch (Exception ex)
            {
                // CRITICAL REQUIREMENT: Never log the email body or credentials. Log only sanitized message.
                _logger.LogError("Failed to send credentials email for supplier {SupplierCode}: {ErrorMessage}", supplierCode, ex.Message);
                return false;
            }
        }
    }
}
