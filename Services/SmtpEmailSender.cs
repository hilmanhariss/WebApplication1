using System.Net.Mail;
using System.Net;
using Microsoft.Extensions.Options;
using System.Threading.Tasks;
using System;
using System.Diagnostics;
using Microsoft.Extensions.Logging;

namespace WebApplication1.Services
{
 public class SmtpOptions
 {
 public string Host { get; set; }
 public int Port { get; set; }
 public bool UseSsl { get; set; }
 public string Username { get; set; }
 public string Password { get; set; }
 public string From { get; set; }
 public bool EnableFallback { get; set; } = false; // default false for production
 }

 public interface IEmailSender
 {
 Task SendEmailAsync(string to, string subject, string htmlMessage);
 }

 public class SmtpEmailSender : IEmailSender
 {
 private readonly SmtpOptions _options;
 private readonly ILogger<SmtpEmailSender> _logger;

 public SmtpEmailSender(IOptions<SmtpOptions> options, ILogger<SmtpEmailSender> logger)
 {
 _options = options.Value ?? new SmtpOptions();
 _logger = logger;
 }

 public async Task SendEmailAsync(string to, string subject, string htmlMessage)
 {
 // If SMTP is not configured, fallback behavior depends on EnableFallback
 if (string.IsNullOrWhiteSpace(_options?.Host) || string.IsNullOrWhiteSpace(_options?.From))
 {
 var msg = $"To: {to}\nSubject: {subject}\nMessage:\n{htmlMessage}";
 if (_options.EnableFallback)
 {
 Debug.WriteLine("[EMAIL FALLBACK] SMTP not configured. Email contents below:");
 Debug.WriteLine(msg);
 Console.WriteLine("[EMAIL FALLBACK] SMTP not configured. Email contents below:");
 Console.WriteLine(msg);
 _logger?.LogInformation("Email fallback: {To} {Subject} - body: {Body}", to, subject, htmlMessage);
 return;
 }
 else
 {
 _logger?.LogError("SMTP is not configured and fallback is disabled. Cannot send email to {To}", to);
 throw new InvalidOperationException("SMTP is not configured.");
 }
 }

 try
 {
 using var client = new SmtpClient(_options.Host, _options.Port)
 {
 EnableSsl = _options.UseSsl,
 Credentials = new NetworkCredential(_options.Username ?? string.Empty, _options.Password ?? string.Empty)
 };

 var mail = new MailMessage()
 {
 From = new MailAddress(_options.From),
 Subject = subject,
 Body = htmlMessage,
 IsBodyHtml = true
 };
 mail.To.Add(to);

 await client.SendMailAsync(mail);
 var successMsg = $"[EMAIL SENT] To: {to} Subject: {subject}";
 Debug.WriteLine(successMsg);
 Console.WriteLine(successMsg);
 _logger?.LogInformation("Sent email to {To} with subject {Subject}", to, subject);
 }
 catch (Exception ex)
 {
 // Log failure to debug output so developer can see what went wrong
 Debug.WriteLine("[EMAIL ERROR] Failed to send email via SMTP");
 Debug.WriteLine(ex.ToString());
 Console.WriteLine("[EMAIL ERROR] Failed to send email via SMTP");
 Console.WriteLine(ex.ToString());
 _logger?.LogError(ex, "Failed to send email to {To}", to);

 if (_options.EnableFallback)
 {
 var fallbackMsg = $"[EMAIL FALLBACK] Email contents below:\nTo: {to}\nSubject: {subject}\nMessage:\n{htmlMessage}";
 Debug.WriteLine(fallbackMsg);
 Console.WriteLine(fallbackMsg);
 _logger?.LogInformation("Email fallback: {To} {Subject}", to, subject);
 }
 else
 {
 throw; // rethrow if fallback is disabled
 }
 }
 }
 }
}
