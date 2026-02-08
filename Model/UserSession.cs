using System;
using System.ComponentModel.DataAnnotations;

namespace WebApplication1.Model
{
 public class UserSession
 {
 [Key]
 public Guid Id { get; set; }
 public string UserId { get; set; }
 public DateTime CreatedAt { get; set; }
 public DateTime LastSeenAt { get; set; }
 public string IpAddress { get; set; }
 public string UserAgent { get; set; }
 public bool IsRevoked { get; set; }
 }
}
