using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using System;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using WebApplication1.Model;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.EntityFrameworkCore;

namespace WebApplication1.Middleware
{
    public class ValidateSessionMiddleware
    {
        private readonly RequestDelegate _next;

        public ValidateSessionMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            if (context.User?.Identity?.IsAuthenticated == true)
            {
                var sessionClaim = context.User.FindFirst("session_id")?.Value;
                var userId = context.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
                if (sessionClaim != null && Guid.TryParse(sessionClaim, out var sessionId))
                {
                    var db = context.RequestServices.GetRequiredService<AuthDbContext>();
                    var session = await db.UserSessions.FirstOrDefaultAsync(s => s.Id == sessionId && s.UserId == userId);
                    if (session == null || session.IsRevoked)
                    {
                        // Session invalid - sign out and redirect to login
                        await context.SignOutAsync();
                        context.Response.Redirect("/Login");
                        return;
                    }
                    else
                    {
                        // Update last seen
                        session.LastSeenAt = DateTime.UtcNow;
                        await db.SaveChangesAsync();
                    }
                }
            }

            await _next(context);
        }
    }
}
