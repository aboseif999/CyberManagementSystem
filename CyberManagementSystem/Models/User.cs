using System.ComponentModel.DataAnnotations;
namespace CyberManagementSystem.Models;

/// <summary>
/// Table USER. One table holds Admin, Staff and Customer (the class diagram's
/// abstract User with three subclasses is mapped by the <see cref="Role"/> column).
/// </summary>
public class User
{
    [Key] public int UserId { get; set; }                       // user_id (PK) - also the "unique ID" used to log in (FR-01)

    [Required, StringLength(100)] public string Name { get; set; } = "";
    [Required, StringLength(100), EmailAddress] public string Email { get; set; } = "";

    /// <summary>PBKDF2 hash, never the plain password (NFR Security).</summary>
    [Required, StringLength(255)] public string PasswordHash { get; set; } = "";

    public UserRole Role { get; set; }
    public int LoyaltyPoints { get; set; }                      // only meaningful for Customers (FR-04)

    // Navigation properties
    public List<Session> SessionsAsCustomer { get; set; } = new();
    public List<Session> SessionsAsStaff { get; set; } = new();
}
