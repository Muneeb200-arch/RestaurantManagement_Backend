using System.ComponentModel.DataAnnotations;

namespace RestaurantManagement.API.DTOs.Orders;

public class UpdateOrderStatusDto
{
    [Required]
    public string Status { get; set; } = string.Empty;
}
