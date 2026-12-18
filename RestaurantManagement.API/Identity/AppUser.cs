
using Microsoft.AspNetCore.Identity;

namespace RestaurantManagement.API.Identity;

public class AppUser : IdentityUser
{
    public string FullName { get; set; } = string.Empty;

    public string? Address { get; set; }

    public bool IsActive { get; set; } = true;
}
