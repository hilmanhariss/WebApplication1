using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using WebApplication1.Model;
using WebApplication1.Models;

namespace WebApplication1.Pages.AccountSettings
{
 public class SessionsModel : PageModel
 {
 private readonly AuthDbContext _context;
 private readonly UserManager<ApplicationUser> _userManager;

 public SessionsModel(AuthDbContext context, UserManager<ApplicationUser> userManager)
 {
 _context = context;
 _userManager = userManager;
 }

 public List<UserSession> Sessions { get; set; }

 public async Task<IActionResult> OnGetAsync()
 {
 var user = await _userManager.GetUserAsync(User);
 if (user == null) return RedirectToPage("/Login");
 Sessions = _context.UserSessions.Where(s => s.UserId == user.Id).OrderByDescending(s => s.CreatedAt).ToList();
 return Page();
 }

 public async Task<IActionResult> OnPostRevokeAsync(Guid id)
 {
 var session = _context.UserSessions.FirstOrDefault(s => s.Id == id);
 if (session != null)
 {
 session.IsRevoked = true;
 await _context.SaveChangesAsync();
 }
 return RedirectToPage();
 }
 }
}
