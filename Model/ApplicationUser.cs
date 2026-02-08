using Microsoft.AspNetCore.Identity;

namespace WebApplication1.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string FirstName { get; set; }
        public string LastName { get; set; }
        public string Gender { get; set; }
        public string NRIC { get; set; } // We will encrypt this before saving
        public DateTime DateOfBirth { get; set; }
        public string ResumePath { get; set; } // Stores the file path, not the actual file
        public string WhoAmI { get; set; }

        // Track when password was last changed
        public DateTime? PasswordChangedAt { get; set; }

        // If true, when a new login occurs other sessions will be revoked
        public bool EnforceSingleSession { get; set; }
    }
}