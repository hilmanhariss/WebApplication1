using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WebApplication1.ViewModels;
using WebApplication1.Models;
using WebApplication1.Model;
using System.Net.Http;
using System.Text.Json;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using System.Linq;

namespace WebApplication1.Pages
{
    public class LoginModel : PageModel
    {
        [BindProperty]
        public Login LModel { get; set; }

        private readonly SignInManager<ApplicationUser> signInManager;
        private readonly UserManager<ApplicationUser> userManager;
        private readonly AuthDbContext _context;
        private readonly IConfiguration _configuration;

        public LoginModel(SignInManager<ApplicationUser> signInManager, UserManager<ApplicationUser> userManager, AuthDbContext context, IConfiguration configuration)
        {
            this.signInManager = signInManager;
            this.userManager = userManager;
            _context = context;
            _configuration = configuration;
        }

        public async Task OnGetAsync()
        {
            // Ensure the "remember this browser"2FA cookie is removed while the user context is still available
            await signInManager.ForgetTwoFactorClientAsync();

            // Clear the normal login session
            await signInManager.SignOutAsync();
        }

        private async Task<bool> VerifyRecaptcha(string token, string action)
        {
            if (string.IsNullOrEmpty(token)) return false;
            var secret = _configuration.GetSection("RecaptchaSettings:SecretKey").Value;
            if (string.IsNullOrEmpty(secret)) return false; // no secret configured

            using var client = new HttpClient();
            var res = await client.PostAsync($"https://www.google.com/recaptcha/api/siteverify?secret={secret}&response={token}", null);
            if (!res.IsSuccessStatusCode) return false;
            var json = await res.Content.ReadAsStringAsync();
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("success", out var successEl) && successEl.GetBoolean())
            {
                // Optional: check action and score
                return true;
            }
            return false;
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (ModelState.IsValid)
            {
                // Verify recaptcha token
                var token = Request.Form["gRecaptchaResponse"].ToString();
                var rec = await VerifyRecaptcha(token, "login");
                if (!rec)
                {
                    ModelState.AddModelError(string.Empty, "reCAPTCHA verification failed. Please try again.");
                    return Page();
                }

                var user = await userManager.FindByEmailAsync(LModel.Email);
                if (user != null)
                {
                    // Diagnostic info to help debug why2FA isn't being required
                    var is2fa = await userManager.GetTwoFactorEnabledAsync(user);
                    var isEmailConfirmed = await userManager.IsEmailConfirmedAsync(user);
                    var providers = await userManager.GetValidTwoFactorProvidersAsync(user);

                    System.Diagnostics.Debug.WriteLine("");
                    System.Diagnostics.Debug.WriteLine("============= LOGIN DIAGNOSTIC REPORT =============");
                    System.Diagnostics.Debug.WriteLine($"User Email: {user.Email}");
                    System.Diagnostics.Debug.WriteLine($"UserName: {user.UserName}");
                    System.Diagnostics.Debug.WriteLine($"TwoFactorEnabled: {is2fa}");
                    System.Diagnostics.Debug.WriteLine($"EmailConfirmed: {isEmailConfirmed}");
                    System.Diagnostics.Debug.WriteLine($"ValidProvidersCount:{providers.Count}");
                    foreach (var p in providers)
                    {
                        System.Diagnostics.Debug.WriteLine($" - Provider: {p}");
                    }
                    System.Diagnostics.Debug.WriteLine("===================================================");
                    System.Diagnostics.Debug.WriteLine("");

                    // If2FA is enabled but there are no valid providers, treat as misconfigured
                    if (is2fa && (providers == null || providers.Count ==0))
                    {
                        ModelState.AddModelError(string.Empty, "Two-factor authentication is enabled for this account but no2FA provider is configured. Please disable2FA from Account Settings and set it up again (confirm your email or configure an authenticator app).");
                        return Page();
                    }

                    // Use PasswordSignInAsync which will return RequiresTwoFactor when2FA is enabled and providers exist
                    var result = await signInManager.PasswordSignInAsync(user.UserName, LModel.Password, LModel.RememberMe, lockoutOnFailure: true);

                    System.Diagnostics.Debug.WriteLine("");
                    System.Diagnostics.Debug.WriteLine("============= SIGNIN RESULT =============");
                    System.Diagnostics.Debug.WriteLine($"Succeeded: {result.Succeeded}");
                    System.Diagnostics.Debug.WriteLine($"RequiresTwoFactor: {result.RequiresTwoFactor}");
                    System.Diagnostics.Debug.WriteLine($"IsLockedOut: {result.IsLockedOut}");
                    System.Diagnostics.Debug.WriteLine($"IsNotAllowed: {result.IsNotAllowed}");
                    System.Diagnostics.Debug.WriteLine("==========================================");
                    System.Diagnostics.Debug.WriteLine("");

                    if (result.Succeeded)
                    {
                        // Create a session record and sign in the user with a session_id claim
                        var session = new WebApplication1.Model.UserSession
                        {
                            Id = Guid.NewGuid(),
                            UserId = user.Id,
                            CreatedAt = DateTime.UtcNow,
                            LastSeenAt = DateTime.UtcNow,
                            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "",
                            UserAgent = Request.Headers["User-Agent"].ToString(),
                            IsRevoked = false
                        };
                        _context.UserSessions.Add(session);
                        await _context.SaveChangesAsync();

                        // revoke other sessions if EnforceSingleSession is true
                        if (user.EnforceSingleSession)
                        {
                            var otherSessions = _context.UserSessions
                                .Where(s => s.UserId == user.Id && s.Id != session.Id);
                            foreach (var s in otherSessions)
                            {
                                s.IsRevoked = true;
                            }
                            await _context.SaveChangesAsync();
                        }

                        // Build principal and add session claim
                        var principal = await signInManager.CreateUserPrincipalAsync(user);
                        var identity = (ClaimsIdentity)principal.Identity;
                        identity.AddClaim(new Claim("session_id", session.Id.ToString()));

                        var props = new AuthenticationProperties { IsPersistent = LModel.RememberMe };
                        await HttpContext.SignInAsync(IdentityConstants.ApplicationScheme, principal, props);

                        return RedirectToPage("Index");
                    }

                    if (result.RequiresTwoFactor)
                    {
                        // Redirect to two-step page which will generate/send the code
                        return RedirectToPage("/LoginTwoStep", new { RememberMe = LModel.RememberMe });
                    }

                    if (result.IsLockedOut)
                    {
                        ModelState.AddModelError("", "User account locked out.");
                        return Page();
                    }
                }
                ModelState.AddModelError("", "Invalid login attempt.");
            }
            return Page();
        }
    }
}