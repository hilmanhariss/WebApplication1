using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WebApplication1.Models;

namespace WebApplication1.Pages
{
 public class ConfirmEmailModel : PageModel
 {
 private readonly UserManager<ApplicationUser> _userManager;
 public string Message { get; set; }
 public bool IsSuccess { get; set; }

 public ConfirmEmailModel(UserManager<ApplicationUser> userManager)
 {
 _userManager = userManager;
 }

 public async Task<IActionResult> OnGetAsync(string userId, string code)
 {
 if (userId == null || code == null) return RedirectToPage("/Index");
 var user = await _userManager.FindByIdAsync(userId);
 if (user == null) return RedirectToPage("/Index");

 var decoded = System.Net.WebUtility.UrlDecode(code);
 var result = await _userManager.ConfirmEmailAsync(user, decoded);
 if (result.Succeeded)
 {
 IsSuccess = true;
 Message = "Thank you for confirming your email.";
 }
 else
 {
 IsSuccess = false;
 Message = "Email confirmation failed.";
 }

 return Page();
 }
 }
}
