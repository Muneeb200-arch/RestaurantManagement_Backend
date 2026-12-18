using System.ComponentModel.DataAnnotations;

namespace RestaurantManagement.API.DTOs.Profile;

public class UpdateCustomerProfileDto
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string FullName { get; set; } = string.Empty;

    [Required]
    [Phone]
    [StringLength(30, MinimumLength = 7)]
    public string Phone { get; set; } = string.Empty;

    [StringLength(500)]
    public string? Address { get; set; }
}
