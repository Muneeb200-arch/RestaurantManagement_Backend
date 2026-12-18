using System.ComponentModel.DataAnnotations;

namespace RestaurantManagement.API.DTOs.Orders;

public class CreateOrderDto
{
    [Required]
    [StringLength(150, MinimumLength = 2)]
    public string CustomerName { get; set; } = string.Empty;

    [Required]
    [StringLength(30, MinimumLength = 7)]
    public string PhoneNumber { get; set; } = string.Empty;

    [Required]
    public string OrderType { get; set; } = "DineIn";

    [StringLength(500)]
    public string? DeliveryAddress { get; set; }

    [StringLength(500)]
    public string? SpecialInstructions { get; set; }

    [Required]
    [MinLength(1)]
    public List<CreateOrderItemDto> Items { get; set; } = new();
}
