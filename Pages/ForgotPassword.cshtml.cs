using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.ComponentModel.DataAnnotations;
using WebApplication1.Models;
using WebApplication1.Services;
using System.Net;
using System.Text.Encodings.Web;
using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;
using System.Net.Http;
using System.Text.Json;

namespace WebApplication1.Pages
{
    public class ForgotPasswordModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IEmailSender _emailSender;
        private readonly ILogger<ForgotPasswordModel> _logger;

        [BindProperty]
        [Required]
        [EmailAddress]
        public string Email { get; set; }

        public string? Message { get; set; }
        public bool IsError { get; set; }

        // Simple in-memory rate limiter: max5 requests per hour per email+IP
        private static readonly ConcurrentDictionary<string, List<DateTime>> _requestLog = new();
        private static readonly TimeSpan _window = TimeSpan.FromHours(1);
        private const int _maxRequestsPerWindow = 5;

        public ForgotPasswordModel(UserManager<ApplicationUser> userManager, IEmailSender emailSender, ILogger<ForgotPasswordModel> logger)
        {
            _userManager = userManager;
            _emailSender = emailSender;
            _logger = logger;
        }

        private async Task<bool> VerifyRecaptcha(string token)
        {
            if (string.IsNullOrEmpty(token)) return false;
            var secret = (HttpContext.RequestServices.GetService(typeof(IConfiguration)) as IConfiguration)?.GetSection("RecaptchaSettings:SecretKey").Value;
            if (string.IsNullOrEmpty(secret)) return false;
            using var client = new HttpClient();
            var res = await client.PostAsync($"https://www.google.com/recaptcha/api/siteverify?secret={secret}&response={token}", null);
            var json = await res.Content.ReadAsStringAsync();
            _logger.LogInformation("ForgotPassword reCAPTCHA response: {Json}", json);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("success", out var successEl) && successEl.GetBoolean()) return true;
            return false;
        }

        public void OnGet() { }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid) return Page();

            // recaptcha
            var tokenValue = Request.Form["g-recaptcha-response"].ToString();
            if (!await VerifyRecaptcha(tokenValue))
            {
                IsError = true;
                Message = "reCAPTCHA verification failed. Please try again.";
                return Page();
            }

            // Rate limiting key: email + remote IP
            var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var key = ($"{Email?.ToLowerInvariant()}|{ip}").ToLowerInvariant();
            var now = DateTime.UtcNow;

            var list = _requestLog.GetOrAdd(key, _ => new List<DateTime>());
            lock (list)
            {
                // remove old entries
                list.RemoveAll(t => t < now - _window);
                if (list.Count >= _maxRequestsPerWindow)
                {
                    IsError = true;
                    Message = "Too many password reset requests. Please try again later.";
                    return Page();
                }
                list.Add(now);
            }

            var user = await _userManager.FindByEmailAsync(Email);
            if (user == null || !(await _userManager.IsEmailConfirmedAsync(user)))
            {
                // Do not reveal that the user does not exist or is not confirmed
                IsError = false;
                Message = "If an account with that email exists, a reset link will be sent.";
                return Page();
            }

            var resetToken = await _userManager.GeneratePasswordResetTokenAsync(user);
            var encoded = WebUtility.UrlEncode(resetToken);
            var scheme = Request.Scheme ?? "https";
            var host = Request.Host.HasValue ? Request.Host.Value : "localhost";
            var callbackUrl = $"{scheme}://{host}/ResetPassword?userId={user.Id}&code={encoded}";
            var message = $"You can reset your password by <a href=\"{HtmlEncoder.Default.Encode(callbackUrl)}\">clicking here</a>.";
            await _emailSender.SendEmailAsync(Email, "Reset Password", message);

            IsError = false;
            Message = "If an account with that email exists, a reset link will be sent.";
            return Page();
        }
    }
}
