using System.ComponentModel.DataAnnotations;

namespace RestaurantManagement.API.DTOs.Staff;

public class UpdateStaffStatusRequestDto
{
    public bool IsActive { get; set; } = true;
}
