using System.ComponentModel.DataAnnotations;

namespace RestaurantManagement.API.DTOs.Auth;

public class CreateStaffRequestDto
{
    [Required]
    [StringLength(100, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    public string Email { get; set; } = string.Empty;

    [Required]
    [RegularExpression(
        @"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d).{8,}$",
        ErrorMessage = "Password must contain at least 8 characters, one uppercase letter, one lowercase letter, and one digit."
    )]
    public string Password { get; set; } = string.Empty;
}