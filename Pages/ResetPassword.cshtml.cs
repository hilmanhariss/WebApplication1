using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using System.ComponentModel.DataAnnotations;
using WebApplication1.Models;
using WebApplication1.Model;
using System.Diagnostics;
using System.Linq;

namespace WebApplication1.Pages
{
 public class ResetPasswordModel : PageModel
 {
 private readonly UserManager<ApplicationUser> _userManager;
 private readonly SignInManager<ApplicationUser> _signInManager;
 private readonly AuthDbContext _context;

 [BindProperty]
 public string UserId { get; set; }
 [BindProperty]
 public string Code { get; set; }

 [BindProperty]
 [Required]
 [DataType(DataType.Password)]
 public string NewPassword { get; set; }
 [BindProperty]
 [Required]
 [DataType(DataType.Password)]
 [Compare("NewPassword")]
 public string ConfirmPassword { get; set; }

 public string? Message { get; set; }
 public bool IsError { get; set; }

 public ResetPasswordModel(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager, AuthDbContext context)
 {
 _userManager = userManager;
 _signInManager = signInManager;
 _context = context;
 }

 public void OnGet(string userId, string code)
 {
 UserId = userId;
 Code = code;
 }

 public async Task<IActionResult> OnPostAsync()
 {
 if (!ModelState.IsValid) return Page();

 var user = await _userManager.FindByIdAsync(UserId);
 if (user == null)
 {
 IsError = true;
 Message = "Invalid request.";
 return Page();
 }

 // Check password history before resetting to prevent reuse
 var histories = _context.PasswordHistories.Where(p => p.UserId == user.Id).OrderByDescending(p => p.CreatedAt).Take(2).ToList();
 foreach (var h in histories)
 {
 var verify = _userManager.PasswordHasher.VerifyHashedPassword(user, h.PasswordHash, NewPassword);
 if (verify == PasswordVerificationResult.Success)
 {
 ModelState.AddModelError(string.Empty, "You cannot reuse a previous password.");
 return Page();
 }
 }

 var decoded = System.Net.WebUtility.UrlDecode(Code);
 var result = await _userManager.ResetPasswordAsync(user, decoded, NewPassword);

 // Diagnostic logging
 Debug.WriteLine("[RESET] ResetPasswordAsync Succeeded: " + result.Succeeded);
 Console.WriteLine("[RESET] ResetPasswordAsync Succeeded: " + result.Succeeded);
 if (!result.Succeeded)
 {
 foreach (var err in result.Errors)
 {
 Debug.WriteLine("[RESET ERROR] " + err.Description);
 Console.WriteLine("[RESET ERROR] " + err.Description);
 }
 }

 if (result.Succeeded)
 {
 // On success: record previous password hash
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

 // Clear access failed count and remove lockout so user can sign in immediately
 await _userManager.ResetAccessFailedCountAsync(user);
 try { await _userManager.SetLockoutEndDateAsync(user, DateTimeOffset.UtcNow.AddMinutes(-5)); } catch { }
 try { await _userManager.SetLockoutEnabledAsync(user, false); await _userManager.UpdateAsync(user); await _userManager.SetLockoutEnabledAsync(user, true); } catch { }

 // Sign in the user automatically after reset (development convenience)
 await _signInManager.SignInAsync(user, isPersistent: false);

 IsError = false;
 Message = "Your password has been reset. You are now signed in.";
 return RedirectToPage("/Index");
 }

 IsError = true;
 Message = string.Join("; ", result.Errors.Select(e => e.Description));
 return Page();
 }
 }
}
