// EmailService — send the OTP email via Gmail SMTP (FREE, notes file #1).
// Turn 2-Step Verification ON in Gmail and create a 16-digit App Password,
// Put it in the Gmail section of appsettings.json. If Gmail is not configured
// we do not even try to send the email — we return the OTP instead
// so the UI can show it with a "Demo OTP" label. It never crashes.
using System.Net;
using System.Net.Mail;

namespace FIRManagementSystem.Services;

public class EmailService
{
    private readonly IConfiguration _config;
    private readonly ILogger<EmailService> _logger;

    public EmailService(IConfiguration config, ILogger<EmailService> logger)
    {
        _config = config;
        _logger = logger;
    }

    // Is Gmail configured? (Both Address + App Password must be filled in)
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(_config["Gmail:Address"]) &&
        !string.IsNullOrWhiteSpace(_config["Gmail:AppPassword"]);

    // Send the OTP email.
    // Returns (Sent, DemoOtp):
    //   Sent=true  -> email sent, DemoOtp null
    //   Sent=false -> Gmail not configured or send failed; DemoOtp = plain OTP
    //                 (the controller shows it with a "Demo OTP" label)
    public async Task<(bool Sent, string? DemoOtp)> SendOtpAsync(string toEmail, string otp)
    {
        if (!IsConfigured)
        {
            _logger.LogWarning("Gmail not configured — OTP shown as Demo OTP instead of email.");
            return (false, otp);
        }

        try
        {
            string from = _config["Gmail:Address"]!;
            using var smtp = new SmtpClient("smtp.gmail.com", 587)
            {
                Credentials = new NetworkCredential(from, _config["Gmail:AppPassword"]),
                EnableSsl = true
            };
            var mail = new MailMessage(
                from,
                toEmail,
                "FIR System - OTP Verification",
                $"Your OTP is: {otp}\nIt expires in 5 minutes.\n\nFIR Management System");
            await smtp.SendMailAsync(mail);
            return (true, null);
        }
        catch (Exception ex)
        {
            // Even if the email fails, the app must not stop — show the OTP in demo mode
            _logger.LogError(ex, "OTP email send failed for {Email}", toEmail);
            return (false, otp);
        }
    }
}
