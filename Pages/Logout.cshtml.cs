using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WebApplication1.Models;
using WebApplication1.Model; // Needed for DB
using System.Security.Claims;

namespace WebApplication1.Pages
{
    public class LogoutModel : PageModel
    {
        private readonly SignInManager<ApplicationUser> signInManager;
        private readonly AuthDbContext _context; // Add DB

        public LogoutModel(SignInManager<ApplicationUser> signInManager, AuthDbContext context)
        {
            this.signInManager = signInManager;
            _context = context;
        }

        public void OnGet() { }

        public async Task<IActionResult> OnPostAsync()
        {
            // Revoke session if present
            var sessionClaim = User.FindFirst("session_id")?.Value;
            if (!string.IsNullOrEmpty(sessionClaim) && Guid.TryParse(sessionClaim, out var sid))
            {
                var session = _context.UserSessions.FirstOrDefault(s => s.Id == sid);
                if (session != null)
                {
                    session.IsRevoked = true;
                    await _context.SaveChangesAsync();
                }
            }

            // Create Audit Log BEFORE signing out (so we know who it was)
            var user = signInManager.Context.User.Identity.Name;
            if (user != null)
            {
                var auditRecord = new AuditLog
                {
                    UserId = user,
                    Action = "Logged Out",
                    Timestamp = DateTime.Now
                };
                _context.AuditLogs.Add(auditRecord);
                await _context.SaveChangesAsync();
            }

            // Ensure the "remember this browser"2FA cookie is removed for the current user
            await signInManager.ForgetTwoFactorClientAsync();

            await signInManager.SignOutAsync();
            return RedirectToPage("Login");
        }
    }
}