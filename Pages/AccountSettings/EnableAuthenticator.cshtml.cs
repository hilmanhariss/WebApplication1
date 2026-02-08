using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.ComponentModel.DataAnnotations;
using WebApplication1.Models;
using System.Text.Encodings.Web;
using WebApplication1.Model;

namespace WebApplication1.Pages.AccountSettings
{
    public class EnableAuthenticatorModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;

        public EnableAuthenticatorModel(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager)
        {
            _userManager = userManager;
            _signInManager = signInManager;
        }

        public string SharedKey { get; set; }
        public string QrCodeImageUrl { get; set; }

        [BindProperty]
        [Required]
        public string Code { get; set; }

        public async Task<IActionResult> OnGetAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToPage("/Login");

            // Generate authenticator key if not exists
            var key = await _userManager.GetAuthenticatorKeyAsync(user);
            if (string.IsNullOrEmpty(key))
            {
                await _userManager.ResetAuthenticatorKeyAsync(user);
                key = await _userManager.GetAuthenticatorKeyAsync(user);
            }
            SharedKey = key;

            // Create otpauth URI
            var issuer = UrlEncoder.Default.Encode("WebApplication1");
            var label = UrlEncoder.Default.Encode($"WebApplication1:{user.Email}");
            var otpauth = $"otpauth://totp/{label}?secret={key}&issuer={issuer}&digits=6";

            // Use Google Chart API to render QR code (dev-friendly)
            var qrData = System.Uri.EscapeDataString(otpauth);
            QrCodeImageUrl = $"https://chart.googleapis.com/chart?cht=qr&chs=200x200&chl={qrData}";

            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null) return RedirectToPage("/Login");

            var isValid = await _userManager.VerifyTwoFactorTokenAsync(user, _userManager.Options.Tokens.AuthenticatorTokenProvider, Code);
            if (!isValid)
            {
                ModelState.AddModelError(string.Empty, "Invalid code. Please try again.");
                // reload shared key and qr to re-display
                SharedKey = await _userManager.GetAuthenticatorKeyAsync(user);
                var issuer = UrlEncoder.Default.Encode("WebApplication1");
                var label = UrlEncoder.Default.Encode($"WebApplication1:{user.Email}");
                var otpauth = $"otpauth://totp/{label}?secret={SharedKey}&issuer={issuer}&digits=6";
                QrCodeImageUrl = $"https://chart.googleapis.com/chart?cht=qr&chs=200x200&chl={System.Uri.EscapeDataString(otpauth)}";
                return Page();
            }

            await _userManager.SetTwoFactorEnabledAsync(user, true);
            await _signInManager.RefreshSignInAsync(user);
            return RedirectToPage("/AccountSettings");
        }
    }
}
