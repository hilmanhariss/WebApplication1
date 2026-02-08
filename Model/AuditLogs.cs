using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Models
{
    public class AuditLog
    {
        [Key]
        public int Id { get; set; }

        public string UserId { get; set; } // Who did it?

        public string Action { get; set; } // What did they do? (e.g., "Login", "Logout")

        public DateTime Timestamp { get; set; } // When did they do it?
    }
}