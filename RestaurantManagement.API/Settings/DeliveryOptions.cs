namespace RestaurantManagement.API.Settings;

public class DeliveryOptions
{
    public const string SectionName = "Delivery";

    public decimal Fee { get; set; } = 250m;

    public decimal FreeDeliveryThreshold { get; set; }

    public decimal MinimumOrderAmount { get; set; }

    public decimal CalculateCharge(decimal itemsSubtotal)
    {
        if (FreeDeliveryThreshold > 0 && itemsSubtotal >= FreeDeliveryThreshold)
        {
            return 0;
        }
        return Fee;
    }
}