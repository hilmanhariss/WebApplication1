using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WebApplication1.ViewModels;
using WebApplication1.Models; // Needed for ApplicationUser
using Microsoft.AspNetCore.DataProtection; // Needed for Encryption
using WebApplication1.Services;
using System.Text.Encodings.Web;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using WebApplication1.Model;
using Microsoft.Extensions.Logging;

namespace WebApplication1.Pages
{
    public class RegisterModel : PageModel
    {
        private readonly UserManager<ApplicationUser> userManager; // Use ApplicationUser
        private readonly SignInManager<ApplicationUser> signInManager;
        private readonly IConfiguration _configuration;
        private readonly IWebHostEnvironment _environment; // To get the folder path
        private readonly IDataProtector _protector; // For Encryption
        private readonly IEmailSender _emailSender;
        private readonly AuthDbContext _context;
        private readonly ILogger<RegisterModel> _logger;

        [BindProperty]
        public Register RModel { get; set; }

        public RegisterModel(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IConfiguration configuration,
            IWebHostEnvironment environment,
            IDataProtectionProvider provider, // Inject Data Protection
            IEmailSender emailSender,
            AuthDbContext context,
            ILogger<RegisterModel> logger)
        {
            this.userManager = userManager;
            this.signInManager = signInManager;
            _configuration = configuration;
            _environment = environment;
            _protector = provider.CreateProtector("My.Secret.Key.For.Encryption");
            _emailSender = emailSender;
            _context = context;
            _logger = logger;
        }

        public void OnGet()
        {
        }

        private async Task<bool> VerifyRecaptcha(string token, string action)
        {
            if (string.IsNullOrEmpty(token)) return false;
            var secret = _configuration.GetSection("RecaptchaSettings:SecretKey").Value;
            if (string.IsNullOrEmpty(secret)) return false; // no secret configured

            using var client = new HttpClient();
            var res = await client.PostAsync($"https://www.google.com/recaptcha/api/siteverify?secret={secret}&response={token}", null);
            var json = await res.Content.ReadAsStringAsync();
            _logger.LogInformation("reCAPTCHA response: {Json}", json);
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            if (root.TryGetProperty("success", out var successEl) && successEl.GetBoolean())
            {
                return true;
            }
            return false;
        }

        private static readonly string[] AllowedExtensions = new[] { ".pdf", ".docx", ".doc", ".jpg", ".jpeg", ".png" };
        private static readonly string[] AllowedMimeSignatures = new[] { "%PDF", "PK\u0003\u0004", "\u00FF\u00D8\u00FF", "\u0000\u0000\u0000\u0014ftyp" };

        public async Task<IActionResult> OnPostAsync()
        {
            if (ModelState.IsValid)
            {
                // Verify recaptcha
                var token = Request.Form["gRecaptchaResponse"].ToString();
                var rec = await VerifyRecaptcha(token, "register");
                if (!rec)
                {
                    ModelState.AddModelError(string.Empty, "reCAPTCHA verification failed. Please try again.");
                    return Page();
                }

                // Sanitize WhoAmI free-text input to prevent stored XSS - simple replace of angle brackets
                RModel.WhoAmI = System.Text.RegularExpressions.Regex.Replace(RModel.WhoAmI ?? string.Empty, "<.*?>", string.Empty);

                //2. Handle File Upload (Resume)
                string resumePath = "";
                if (RModel.Resume != null)
                {
                    // Check file size (e.g., max5MB)
                    if (RModel.Resume.Length >5 *1024 *1024)
                    {
                        ModelState.AddModelError("Resume", "File size cannot exceed5MB.");
                        return Page();
                    }

                    var ext = Path.GetExtension(RModel.Resume.FileName).ToLowerInvariant();
                    if (!AllowedExtensions.Contains(ext))
                    {
                        ModelState.AddModelError("Resume", "File type not allowed. Only pdf, docx, doc, jpg, png are allowed.");
                        return Page();
                    }

                    // Basic MIME type check - read start of file and compare signature
                    using var stream = RModel.Resume.OpenReadStream();
                    var header = new byte[8];
                    await stream.ReadAsync(header.AsMemory(0, header.Length));
                    var headerStr = System.Text.Encoding.Default.GetString(header);
                    bool signatureOk = AllowedMimeSignatures.Any(sig => headerStr.Contains(sig));
                    if (!signatureOk)
                    {
                        ModelState.AddModelError("Resume", "File MIME signature not allowed.");
                        return Page();
                    }

                    // Save the file
                    var uploadsFolder = Path.Combine(_environment.WebRootPath, "resumes");
                    if (!Directory.Exists(uploadsFolder)) Directory.CreateDirectory(uploadsFolder);

                    // Use a GUID to prevent filename conflicts
                    string uniqueFileName = Guid.NewGuid().ToString() + "_" + RModel.Resume.FileName;
                    string filePath = Path.Combine(uploadsFolder, uniqueFileName);

                    using (var fileStream = new FileStream(filePath, FileMode.Create))
                    {
                        await RModel.Resume.CopyToAsync(fileStream);
                    }
                    resumePath = uniqueFileName;
                }

                //3. Create User & Encrypt NRIC
                var user = new ApplicationUser()
                {
                    UserName = RModel.Email,
                    Email = RModel.Email,
                    FirstName = RModel.FirstName,
                    LastName = RModel.LastName,
                    Gender = RModel.Gender,
                    DateOfBirth = RModel.DateOfBirth,
                    WhoAmI = RModel.WhoAmI,
                    ResumePath = resumePath,
                    // ENCRYPTION HAPPENS HERE
                    NRIC = _protector.Protect(RModel.NRIC)
                };

                //4. Save to DB
                var result = await userManager.CreateAsync(user, RModel.Password);

                if (result.Succeeded)
                {
                    // Audit: registration
                    var auditRecord = new AuditLog { UserId = user.Email, Action = "Registered", Timestamp = DateTime.Now };
                    _context.AuditLogs.Add(auditRecord);
                    await _context.SaveChangesAsync();

                    // Generate email confirmation token and send email
                    var token2 = await userManager.GenerateEmailConfirmationTokenAsync(user);
                    var encodedToken = WebUtility.UrlEncode(token2);

                    string callbackUrl = null;
                    try
                    {
                        callbackUrl = Url.Page("/ConfirmEmail", null, new { userId = user.Id, code = encodedToken }, Request.Scheme);
                    }
                    catch { callbackUrl = null; }

                    if (string.IsNullOrEmpty(callbackUrl))
                    {
                        // Build the URL manually if Url.Page failed
                        var scheme = Request.Scheme ?? "https";
                        var host = Request.Host.HasValue ? Request.Host.Value : "localhost";
                        callbackUrl = $"{scheme}://{host}/ConfirmEmail?userId={user.Id}&code={encodedToken}";
                    }

                    // Log the callback URL so it's always visible in debug output
                    System.Diagnostics.Debug.WriteLine($"[CONFIRMATION LINK] {callbackUrl}");
                    Console.WriteLine($"[CONFIRMATION LINK] {callbackUrl}");

                    var message = $"Please confirm your account by <a href=\"{HtmlEncoder.Default.Encode(callbackUrl)}\">clicking here</a>.";

                    await _emailSender.SendEmailAsync(user.Email, "Confirm your email", message);

                    // Redirect to a confirmation page instructing user to check email
                    return RedirectToPage("/RegisterConfirmation", new { email = user.Email });
                }

                if (!result.Succeeded)
                {
                    foreach (var error in result.Errors)
                    {
                        if (error.Code.Contains("Duplicate"))
                        {
                            ModelState.AddModelError("", "A user with that email already exists.");
                        }
                        else
                        {
                            ModelState.AddModelError("", error.Description);
                        }
                    }
                }
            }
            return Page();
        }
    }
}