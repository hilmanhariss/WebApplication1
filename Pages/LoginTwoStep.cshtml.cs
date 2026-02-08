using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.ComponentModel.DataAnnotations;
using WebApplication1.Models;
using WebApplication1.Model; // Needed for Database
using WebApplication1.Services;

namespace WebApplication1.Pages
{
    public class LoginTwoStepModel : PageModel
    {
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly AuthDbContext _context; // Add DB Context
        private readonly IEmailSender _emailSender;

        public LoginTwoStepModel(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager, AuthDbContext context, IEmailSender emailSender)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _context = context;
            _emailSender = emailSender;
        }

        [BindProperty]
        [Required]
        public string TwoFactorCode { get; set; }

        [BindProperty(SupportsGet = true)]
        public bool RememberMe { get; set; }

        public string SelectedProvider { get; set; }

        public async Task<IActionResult> OnGetAsync()
        {
            var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
            if (user == null) return RedirectToPage("/Login");

            var providers = await _userManager.GetValidTwoFactorProvidersAsync(user);
            // Prefer Authenticator if available
            if (providers.Contains("Authenticator"))
            {
                SelectedProvider = "Authenticator";
            }
            else if (providers.Contains("Email"))
            {
                SelectedProvider = "Email";
                var token = await _userManager.GenerateTwoFactorTokenAsync(user, "Email");
                var subject = "Your2FA security code";
                var message = $"Your security code is: {token}";
                await _emailSender.SendEmailAsync(user.Email, subject, message);
            }

            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid) return Page();

            var provider = SelectedProvider;
            // If provider not set at post, detect again
            if (string.IsNullOrEmpty(provider))
            {
                var userForProvider = await _signInManager.GetTwoFactorAuthenticationUserAsync();
                var providers = await _userManager.GetValidTwoFactorProvidersAsync(userForProvider);
                provider = providers.Contains("Authenticator") ? "Authenticator" : "Email";
            }

            var result = await _signInManager.TwoFactorSignInAsync(provider, TwoFactorCode, RememberMe, false);

            if (result.Succeeded)
            {
                var user = await _signInManager.GetTwoFactorAuthenticationUserAsync();
                if (user != null)
                {
                    var auditRecord = new AuditLog
                    {
                        UserId = user.Email,
                        Action = "Logged In (2FA)",
                        Timestamp = DateTime.Now
                    };
                    _context.AuditLogs.Add(auditRecord);
                    await _context.SaveChangesAsync();
                }

                return RedirectToPage("/Index");
            }

            ModelState.AddModelError("", "Invalid Code");
            return Page();
        }
    }
}