using System.Linq.Expressions;

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;

using RestaurantManagement.API.Data;
using RestaurantManagement.API.DTOs.Billing;
using RestaurantManagement.API.Models;
using RestaurantManagement.API.Settings;

namespace RestaurantManagement.API.Services;

public class PaymentFlowException : Exception
{
    public int StatusCode { get; }

    public PaymentFlowException(int statusCode, string message)
        : base(message)
    {
        StatusCode = statusCode;
    }
}

public enum FulfillmentStatus
{
    Paid,        // marked as paid just now
    AlreadyPaid, // was already paid by this session
    NotPaid,     // Stripe has not received the money yet
    NotFound,    // no matching payment
    Forbidden,   // the payment belongs to another customer
    Mismatch     // the session does not match the payment
}

public record CheckoutSessionResult(string ClientSecret, string SessionId);

public record FulfillmentResult(
    FulfillmentStatus Status,
    PaymentResponseDto? Payment,
    string? Message = null);

public class StripePaymentService
{
    private readonly RestaurantDbContext _context;
    private readonly StripeOptions _options;
    private readonly ILogger<StripePaymentService> _logger;

    private SessionService? _sessions;

    public StripePaymentService(
        RestaurantDbContext context,
        IOptions<StripeOptions> options,
        ILogger<StripePaymentService> logger)
    {
        _context = context;
        _options = options.Value;
        _logger = logger;
    }

    private SessionService Sessions
    {
        get
        {
            if (string.IsNullOrWhiteSpace(_options.SecretKey))
            {
                throw new PaymentFlowException(
                    503,
                    "Card payments are not set up yet.");
            }

            return _sessions ??= new SessionService(
                new StripeClient(_options.SecretKey));
        }
    }

    public string PublishableKey => _options.PublishableKey;

    public string Currency => _options.Currency.ToLowerInvariant();

    // Money to Stripe's smallest unit
    private static long ToMinorUnits(decimal amount) =>
        (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);

    // 1. Start a card payment
    public async Task<CheckoutSessionResult> CreateCheckoutSessionAsync(
        int orderId,
        string customerId)
    {
        var payment = await LoadPaymentAsync(
            p => p.Bill != null && p.Bill.OrderId == orderId);

        if (payment?.Bill?.Order == null ||
            payment.Bill.Order.CustomerId != customerId)
        {
            throw new PaymentFlowException(404, "Order not found.");
        }

        Session? paidSession = null;
        CheckoutSessionResult? result = null;

        await using (var transaction =
            await _context.Database.BeginTransactionAsync())
        {
    
            await _context.Database.ExecuteSqlInterpolatedAsync(
                $"SELECT \"Id\" FROM \"Payments\" WHERE \"Id\" = {payment.Id} FOR UPDATE");

            await _context.Entry(payment).ReloadAsync();

            if (payment.Status == "Paid")
            {
                throw new PaymentFlowException(
                    409, "This order has already been paid.");
            }

            if (payment.Status != "Pending")
            {
                throw new PaymentFlowException(
                    409, "This payment can no longer be paid.");
            }

            // A cancelled order cannot be paid.
            if (payment.Bill.Order.Status == "Cancelled")
            {
                throw new PaymentFlowException(
                    409, "This order was cancelled, so it cannot be paid.");
            }

            // Reuse the open session if there is one.
            if (!string.IsNullOrEmpty(payment.StripeSessionId))
            {
                var existing = await Sessions.GetAsync(payment.StripeSessionId);

                if (existing.PaymentStatus == "paid")
                {
                    paidSession = existing;
                }
                else if (existing.Status == "open" &&
                         !string.IsNullOrEmpty(existing.ClientSecret))
                {
                    result = new CheckoutSessionResult(
                        existing.ClientSecret, existing.Id);
                }

                // Otherwise it expired, and a new session is created below.
            }

            if (paidSession == null && result == null)
            {
                var bill = payment.Bill;
                var currency = Currency;
                var expectedTotal = ToMinorUnits(payment.Amount);

                // One line per dish, plus the delivery charge when there is one.
                var lineItems = bill.Items
                    .Select(item => BuildLineItem(
                        item.ItemName,
                        ToMinorUnits(item.UnitPrice),
                        item.Quantity,
                        currency))
                    .ToList();

                var deliveryCharge = Math.Round(
                    bill.TotalAmount - bill.Subtotal, 2);

                if (deliveryCharge > 0)
                {
                    lineItems.Add(BuildLineItem(
                        "Delivery charge",
                        ToMinorUnits(deliveryCharge),
                        1,
                        currency));
                }

                // The charge must equal the payment amount exactly.
                // If the lines do not add up, charge one line instead.
                var linesTotal = lineItems.Sum(
                    line => (line.PriceData!.UnitAmount ?? 0) * (line.Quantity ?? 1));

                if (linesTotal != expectedTotal)
                {
                    lineItems = new List<SessionLineItemOptions>
                    {
                        BuildLineItem(
                            $"Order {bill.Order!.OrderNumber}",
                            expectedTotal,
                            1,
                            currency)
                    };
                }

                var metadata = new Dictionary<string, string>
                {
                    ["paymentId"] = payment.Id.ToString(),
                    ["orderId"] = bill.OrderId.ToString(),
                    ["orderNumber"] = bill.Order!.OrderNumber,
                    ["billNumber"] = bill.BillNumber
                };

                var session = await Sessions.CreateAsync(new SessionCreateOptions
                {
                    Mode = "payment",

                    // Shows the payment form inside the app instead of a Stripe page.
                    UiMode = _options.UiMode,

                    // Stay in the app when the payment is done.
                    RedirectOnCompletion = "never",

                    AllowedPaymentMethodTypes = new List<string> { "card" },

                    LineItems = lineItems,

                    ClientReferenceId = bill.Order.OrderNumber,

                    ExpiresAt = DateTime.UtcNow.AddMinutes(60),

                    Metadata = metadata,

                    PaymentIntentData = new SessionPaymentIntentDataOptions
                    {
                        Description = $"Order {bill.Order.OrderNumber} ({bill.BillNumber})",
                        Metadata = metadata
                    }
                });

                payment.PaymentMethod = "Card";
                payment.StripeSessionId = session.Id;

                await _context.SaveChangesAsync();

                result = new CheckoutSessionResult(
                    session.ClientSecret, session.Id);
            }

            await transaction.CommitAsync();
        }

        // Already paid: finish it now, outside the lock.
        if (paidSession != null)
        {
            await FulfillAsync(paidSession, customerId);

            throw new PaymentFlowException(
                409, "This order has already been paid.");
        }

        return result!;
    }

    // 2. Mark a payment as paid, after Stripe confirms it
    public async Task<FulfillmentResult> FulfillSessionAsync(
        string sessionId,
        string? requiredCustomerId)
    {
        var session = await Sessions.GetAsync(sessionId);

        return await FulfillAsync(session, requiredCustomerId);
    }

    private async Task<FulfillmentResult> FulfillAsync(
        Session session,
        string? requiredCustomerId)
    {
        // Ask Stripe, not the app, whether the money arrived.
        if (session.PaymentStatus != "paid")
        {
            return new FulfillmentResult(FulfillmentStatus.NotPaid, null);
        }

        if (session.Metadata == null ||
            !session.Metadata.TryGetValue("paymentId", out var rawId) ||
            !int.TryParse(rawId, out var paymentId))
        {
            _logger.LogWarning(
                "Stripe session {SessionId} has no paymentId.", session.Id);

            return new FulfillmentResult(FulfillmentStatus.NotFound, null);
        }

        var payment = await LoadPaymentAsync(p => p.Id == paymentId);

        if (payment == null)
        {
            return new FulfillmentResult(FulfillmentStatus.NotFound, null);
        }

        if (requiredCustomerId != null &&
            payment.Bill?.Order?.CustomerId != requiredCustomerId)
        {
            return new FulfillmentResult(FulfillmentStatus.Forbidden, null);
        }

        string? replacedSessionId = null;

        if (payment.StripeSessionId != session.Id)
        {
            if (payment.Status == "Pending" && payment.PaymentMethod == "Card")
            {
                replacedSessionId = payment.StripeSessionId;
            }
            else
            {
                _logger.LogError(
                    "Stripe session {SessionId} was paid but cannot be applied to payment {PaymentId}. " +
                    "The customer may need a refund.",
                    session.Id, payment.Id);

                return new FulfillmentResult(
                    FulfillmentStatus.Mismatch,
                    null,
                    "This payment session is no longer active.");
            }
        }

        // What Stripe took must equal what we expected.
        if (session.AmountTotal != ToMinorUnits(payment.Amount) ||
            !string.Equals(session.Currency, Currency,
                StringComparison.OrdinalIgnoreCase))
        {
            _logger.LogError(
                "Stripe session {SessionId} amount or currency does not match payment {PaymentId}.",
                session.Id, payment.Id);

            return new FulfillmentResult(
                FulfillmentStatus.Mismatch,
                null,
                "The paid amount does not match this bill.");
        }

        if (payment.Status == "Paid")
        {
            return new FulfillmentResult(
                FulfillmentStatus.AlreadyPaid,
                ToResponse(payment, payment.Receipt?.ReceiptNumber));
        }

        if (payment.Status != "Pending")
        {
            return new FulfillmentResult(
                FulfillmentStatus.Mismatch,
                null,
                "This payment cannot be completed.");
        }

        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        try
        {
            payment.Status = "Paid";
            payment.PaidAt = DateTime.UtcNow;
            payment.PaymentMethod = "Card";
            payment.StripeSessionId = session.Id;
            payment.StripePaymentIntentId = session.PaymentIntentId;

            // Same receipt number format as cash payments.
            var receipt = new Receipt
            {
                ReceiptNumber =
                    $"REC-{DateTime.UtcNow:yyMM}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}",

                PaymentId = payment.Id,

                AmountPaid = payment.Amount,

                PaymentMethod = "Card",

                IssuedAt = DateTime.UtcNow
            };

            _context.Receipts.Add(receipt);

            await _context.SaveChangesAsync();

            await transaction.CommitAsync();

            // Close any other payment form still open for this order,
            // so it can never be paid a second time.
            await ExpireQuietlyAsync(replacedSessionId);

            return new FulfillmentResult(
                FulfillmentStatus.Paid,
                ToResponse(payment, receipt.ReceiptNumber));
        }
        catch (DbUpdateException)
        {
            await transaction.RollbackAsync();

            // The webhook and the app can arrive together. The second one lands here.
            _context.ChangeTracker.Clear();

            var current = await LoadPaymentAsync(p => p.Id == paymentId);

            if (current?.Status == "Paid")
            {
                return new FulfillmentResult(
                    FulfillmentStatus.AlreadyPaid,
                    ToResponse(current, current.Receipt?.ReceiptNumber));
            }

            throw;
        }
    }

    // 3. The customer decides to pay cash instead
    public async Task SwitchToCashAsync(int orderId, string customerId)
    {
        var payment = await LoadPaymentAsync(
            p => p.Bill != null && p.Bill.OrderId == orderId);

        if (payment?.Bill?.Order == null ||
            payment.Bill.Order.CustomerId != customerId)
        {
            throw new PaymentFlowException(404, "Order not found.");
        }

        if (payment.Status != "Pending")
        {
            throw new PaymentFlowException(
                409, "Only unpaid orders can be changed to cash.");
        }

        if (!string.IsNullOrEmpty(payment.StripeSessionId))
        {
            var session = await Sessions.GetAsync(payment.StripeSessionId);

            // Paid in the meantime: keep it as a card payment.
            if (session.PaymentStatus == "paid")
            {
                await FulfillAsync(session, customerId);

                throw new PaymentFlowException(
                    409, "This order was already paid by card.");
            }

            // Close the open form so it cannot be paid later.
            if (session.Status == "open")
            {
                try
                {
                    await Sessions.ExpireAsync(session.Id);
                }
                catch (StripeException ex)
                {
                    _logger.LogWarning(ex,
                        "Could not expire Stripe session {SessionId}.",
                        session.Id);
                }
            }
        }

        payment.PaymentMethod = "COD";
        payment.StripeSessionId = null;

        await _context.SaveChangesAsync();
    }

    // Helpers
    // Closes a Stripe session if it is still open.
    private async Task ExpireQuietlyAsync(string? sessionId)
    {
        if (string.IsNullOrEmpty(sessionId))
        {
            return;
        }

        try
        {
            var session = await Sessions.GetAsync(sessionId);

            if (session.Status == "open")
            {
                await Sessions.ExpireAsync(sessionId);
            }
        }
        catch (StripeException ex)
        {
            _logger.LogWarning(ex,
                "Could not expire Stripe session {SessionId}.", sessionId);
        }
    }

    private Task<Payment?> LoadPaymentAsync(
        Expression<Func<Payment, bool>> predicate)
    {
        return _context.Payments
            .Include(p => p.Bill).ThenInclude(b => b!.Order)
            .Include(p => p.Bill).ThenInclude(b => b!.Items)
            .Include(p => p.Receipt)
            .FirstOrDefaultAsync(predicate);
    }

    private static SessionLineItemOptions BuildLineItem(
        string name,
        long unitAmount,
        long quantity,
        string currency)
    {
        return new SessionLineItemOptions
        {
            Quantity = quantity,

            PriceData = new SessionLineItemPriceDataOptions
            {
                Currency = currency,

                UnitAmount = unitAmount,

                ProductData = new SessionLineItemPriceDataProductDataOptions
                {
                    Name = name
                }
            }
        };
    }

    private static PaymentResponseDto ToResponse(
        Payment payment,
        string? receiptNumber)
    {
        return new PaymentResponseDto
        {
            Id = payment.Id,
            BillId = payment.BillId,
            BillNumber = payment.Bill?.BillNumber ?? string.Empty,
            OrderId = payment.Bill?.OrderId ?? 0,
            OrderNumber = payment.Bill?.Order?.OrderNumber ?? string.Empty,
            OrderStatus = payment.Bill?.Order?.Status ?? string.Empty,
            CustomerName = payment.Bill?.CustomerName ?? string.Empty,
            PhoneNumber = payment.Bill?.PhoneNumber ?? string.Empty,
            Amount = payment.Amount,
            PaymentMethod = payment.PaymentMethod,
            Status = payment.Status,
            CreatedAt = payment.CreatedAt,
            PaidAt = payment.PaidAt,
            ConfirmedByUserId = payment.ConfirmedByUserId,
            ReceiptNumber = receiptNumber
        };
    }
}