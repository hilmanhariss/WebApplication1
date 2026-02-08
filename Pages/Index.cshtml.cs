using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WebApplication1.Models; // Needed to see 'ApplicationUser'

namespace WebApplication1.Pages
{
    // [Authorize] ensures only logged-in users can access this page
    [Authorize]
    public class IndexModel : PageModel
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IDataProtector _protector;
        private readonly ILogger<IndexModel> _logger;

        // Constructor: We inject the User Manager and the Encryption Provider
        public IndexModel(ILogger<IndexModel> logger, UserManager<ApplicationUser> userManager, IDataProtectionProvider provider)
        {
            _logger = logger;
            _userManager = userManager;

            // IMPORTANT: This string MUST match the one used in Register.cshtml.cs
            _protector = provider.CreateProtector("My.Secret.Key.For.Encryption");
        }

        // These properties hold the data for the View to display
        public ApplicationUser CurrentUser { get; set; }
        public string DecryptedNRIC { get; set; }

        public async Task<IActionResult> OnGetAsync()
        {
            // 1. Get the currently logged-in user
            var user = await _userManager.GetUserAsync(User);

            // 2. If for some reason user is null (e.g. session lost), force login
            if (user == null)
            {
                return RedirectToPage("/Login");
            }

            CurrentUser = user;

            // 3. Decrypt the NRIC
            try
            {
                DecryptedNRIC = _protector.Unprotect(user.NRIC);
            }
            catch
            {
                // If decryption fails (e.g. old data), show error
                DecryptedNRIC = "Error decrypting data";
            }

            return Page();
        }
    }
}