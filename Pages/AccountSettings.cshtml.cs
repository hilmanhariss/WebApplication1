using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WebApplication1.Models;

namespace WebApplication1.Pages
{
    public class AccountSettingsModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;

        public AccountSettingsModel(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager)
        {
            _userManager = userManager;
            _signInManager = signInManager;
        }

        public bool Is2FAEnabled { get; set; }
        public bool EnforceSingleSession { get; set; }

        public async Task<IActionResult> OnGetAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToPage("/Login");

            // Check current status
            Is2FAEnabled = await _userManager.GetTwoFactorEnabledAsync(user);
            EnforceSingleSession = user.EnforceSingleSession;
            return Page();
        }

        public async Task<IActionResult> OnPostEnable2FAAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToPage("/Login");

            // For convenience in development/testing: ensure email is marked confirmed so Email2FA can work
            var emailConfirmed = await _userManager.IsEmailConfirmedAsync(user);
            if (!emailConfirmed)
            {
                var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
                await _userManager.ConfirmEmailAsync(user, token);
            }

            await _userManager.SetTwoFactorEnabledAsync(user, true);

            // Force the user to re-authenticate so2FA will be required next time
            await _signInManager.SignOutAsync();

            return RedirectToPage("/Login");
        }

        public async Task<IActionResult> OnPostDisable2FAAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToPage("/Login");

            await _userManager.SetTwoFactorEnabledAsync(user, false);

            // Force sign out so authentication cookie does not carry old state
            await _signInManager.SignOutAsync();

            return RedirectToPage("/Login");
        }

        public async Task<IActionResult> OnPostToggleSingleSessionAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToPage("/Login");

            user.EnforceSingleSession = !user.EnforceSingleSession;
            await _userManager.UpdateAsync(user);

            // Sign out so changes take effect
            await _signInManager.SignOutAsync();
            return RedirectToPage();
        }
    }
}