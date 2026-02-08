using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WebApplication1.Models;
using WebApplication1.ViewModels;
using WebApplication1.Model;
using System.Linq;
using Microsoft.Extensions.Configuration;
using System;

namespace WebApplication1.Pages
{
    public class ChangePasswordModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly AuthDbContext _context;
        private readonly IConfiguration _configuration;

        public ChangePasswordModel(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager, AuthDbContext context, IConfiguration configuration)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _context = context;
            _configuration = configuration;
        }

        [BindProperty]
        public ChangePassword Input { get; set; }

        public void OnGet()
        {
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (!ModelState.IsValid)
            {
                return Page();
            }

            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToPage("/Login");
            }

            // Enforce minimum password age (prevent frequent password changes)
            var minAgeDays = _configuration.GetValue<int>("PasswordPolicy:MinPasswordAgeDays", 0);
            if (minAgeDays > 0 && user.PasswordChangedAt.HasValue)
            {
                var age = DateTime.UtcNow - user.PasswordChangedAt.Value;
                if (age < TimeSpan.FromDays(minAgeDays))
                {
                    ModelState.AddModelError(string.Empty, $"You can only change your password every {minAgeDays} day(s). Please try again later.");
                    return Page();
                }
            }

            // Check password history: disallow reuse of last 2 passwords
            var histories = _context.PasswordHistories.Where(p => p.UserId == user.Id).OrderByDescending(p => p.CreatedAt).Take(2).ToList();
            foreach (var h in histories)
            {
                var verify = _userManager.PasswordHasher.VerifyHashedPassword(user, h.PasswordHash, Input.NewPassword);
                if (verify == PasswordVerificationResult.Success)
                {
                    ModelState.AddModelError(string.Empty, "You cannot reuse a previous password.");
                    return Page();
                }
            }

            // Attempt to change the password
            var changePasswordResult = await _userManager.ChangePasswordAsync(user, Input.CurrentPassword, Input.NewPassword);

            if (!changePasswordResult.Succeeded)
            {
                foreach (var error in changePasswordResult.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                return Page();
            }

            // On success: store the old hash into history
            var ph = new PasswordHistory
            {
                UserId = user.Id,
                PasswordHash = user.PasswordHash,
                CreatedAt = DateTime.UtcNow
            };
            _context.PasswordHistories.Add(ph);
            await _context.SaveChangesAsync();

            // Update password changed timestamp
            user.PasswordChangedAt = DateTime.UtcNow;
            await _userManager.UpdateAsync(user);

            // Keep only last 2 history entries
            var toRemove = _context.PasswordHistories.Where(p => p.UserId == user.Id).OrderByDescending(p => p.CreatedAt).Skip(2).ToList();
            if (toRemove.Any())
            {
                _context.PasswordHistories.RemoveRange(toRemove);
                await _context.SaveChangesAsync();
            }

            // Refresh the user's session so they don't get logged out
            await _signInManager.RefreshSignInAsync(user);

            TempData["Message"] = "Your password has been changed successfully.";
            return RedirectToPage();
        }
    }
}