using CyberManagementSystem.Models;

namespace CyberManagementSystem.Helpers;

/// <summary>The three areas of the site. Each is protected by an authorization policy (FR-02).</summary>
public enum Area { Admin, Staff, Customer }

/// <summary>
/// Single place that says which role may open which area (FR-02).
/// Admin = everything the staff can do + admin screens. Customer = only the customer portal.
/// The same rule feeds the ASP.NET authorization policies in Program.cs and is unit-tested.
/// </summary>
public static class AccessControl
{
    public static bool IsAllowed(UserRole role, Area area) => area switch
    {
        Area.Admin    => role == UserRole.Admin,
        Area.Staff    => role == UserRole.Admin || role == UserRole.Staff,
        Area.Customer => role == UserRole.Customer,
        _ => false
    };

    public const string AdminPolicy = "AdminOnly";
    public const string StaffPolicy = "StaffArea";
    public const string CustomerPolicy = "CustomerArea";
}
