using System.ComponentModel.DataAnnotations;

using Microsoft.EntityFrameworkCore;

namespace RestaurantManagement.API.Models;

// A Stripe session can belong to only one payment
[Index(nameof(StripeSessionId), IsUnique = true)]
public class Payment
{
    public int Id { get; set; }

    public int BillId { get; set; }

    public decimal Amount { get; set; }

    public string PaymentMethod { get; set; } = "COD";

    public string Status { get; set; } = "Pending";

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? PaidAt { get; set; }

    // Admin or Staff member ID
    public string? ConfirmedByUserId { get; set; }

    // Card payments through Stripe
    [MaxLength(255)]
    public string? StripeSessionId { get; set; }

    // Filled in when the card payment succeeds
    [MaxLength(255)]
    public string? StripePaymentIntentId { get; set; }

    // Navigation properties
    public Bill? Bill { get; set; }

    public Receipt? Receipt { get; set; }
}
