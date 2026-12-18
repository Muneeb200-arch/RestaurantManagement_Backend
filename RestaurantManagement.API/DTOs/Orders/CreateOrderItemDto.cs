using System.ComponentModel.DataAnnotations;

namespace RestaurantManagement.API.DTOs.Orders;

public class CreateOrderItemDto
{
    [Range(1, int.MaxValue)]
    public int MenuItemId { get; set; }

    [Range(1, 100)]
    public int Quantity { get; set; }
}