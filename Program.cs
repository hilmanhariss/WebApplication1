using Microsoft.AspNetCore.Identity;
using WebApplication1.Model; // For AuthDbContext
using WebApplication1.Models; // For ApplicationUser
using WebApplication1.Services; // For email sender
using WebApplication1.Middleware;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddRazorPages();

builder.Services.AddDbContext<AuthDbContext>();

// 1. Configure Identity with ApplicationUser and strict security options
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    // Password Requirements
    options.Password.RequiredLength = 12;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = true;
    options.Password.RequireNonAlphanumeric = true;
    options.Password.RequireDigit = true;

    // Account Lockout
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.MaxFailedAccessAttempts = 3;
    options.Lockout.AllowedForNewUsers = true;
})
.AddEntityFrameworkStores<AuthDbContext>()
.AddDefaultTokenProviders(); // <--- THIS WAS MISSING! ADD THIS LINE.

// 2. Enforce Single Session / Detect Multiple Logins
// This forces the app to validate the Security Stamp immediately on every request.
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.Zero;
});

// 3. Configure Cookie Settings (Paths & Timeout)
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Login";       // Redirect to your custom Login page
    options.LogoutPath = "/Logout";     // Redirect to your custom Logout page
    options.AccessDeniedPath = "/Errors/403"; // Redirect to custom 403 page

    options.Cookie.Name = "AspNetCore.Identity.Application";
    options.ExpireTimeSpan = TimeSpan.FromMinutes(20); // Session timeout
    options.SlidingExpiration = true; // Reset timer if user is active
});

// Email sender config - read from configuration
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection("Smtp"));
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();

// Logging
builder.Services.AddLogging();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
}

// 4. Global Error Handling (for 404 and 403)
app.UseStatusCodePagesWithReExecute("/Errors/{0}");

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();

// Add session validation middleware after authentication
app.UseMiddleware<ValidateSessionMiddleware>();

app.UseAuthorization();

app.MapRazorPages();

app.Run();