using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using Stripe;
using Stripe.Checkout;
using System.ComponentModel.DataAnnotations;
using System.Security.Claims;

using RestaurantManagement.API.Services;
using RestaurantManagement.API.Settings;

namespace RestaurantManagement.API.Controllers;

public class CreateStripeSessionRequest
{
    [Required]
    public int OrderId { get; set; }
}

public class ConfirmStripePaymentRequest
{
    [Required]
    public string SessionId { get; set; } = string.Empty;
}

// Card payments. Only Customers can start a card payment.
// The webhook is called by Stripe, so it has no login.
[Authorize(Roles = "Customer")]
[ApiController]
[Route("api/payments/stripe")]
public class StripePaymentsController : ControllerBase
{
    private readonly StripePaymentService _stripe;
    private readonly StripeOptions _options;
    private readonly ILogger<StripePaymentsController> _logger;

    public StripePaymentsController(
        StripePaymentService stripe,
        IOptions<StripeOptions> options,
        ILogger<StripePaymentsController> logger)
    {
        _stripe = stripe;
        _options = options.Value;
        _logger = logger;
    }

    // GET: api/payments/stripe/config
    // The publishable key is meant to be public.
    [HttpGet("config")]
    public ActionResult GetConfig()
    {
        if (string.IsNullOrWhiteSpace(_stripe.PublishableKey))
        {
            return StatusCode(503, new
            {
                message = "Card payments are not set up yet."
            });
        }

        return Ok(new
        {
            publishableKey = _stripe.PublishableKey,
            currency = _stripe.Currency
        });
    }

    // POST: api/payments/stripe/checkout-session
    // Starts (or resumes) a card payment for one of the customer's orders.
    [HttpPost("checkout-session")]
    public async Task<ActionResult> CreateCheckoutSession(
        CreateStripeSessionRequest request)
    {
        var customerId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(customerId))
            return Unauthorized();

        return await Run(async () =>
        {
            var result = await _stripe.CreateCheckoutSessionAsync(
                request.OrderId, customerId);

            return Ok(new
            {
                clientSecret = result.ClientSecret,
                sessionId = result.SessionId
            });
        });
    }

    // POST: api/payments/stripe/confirm
    [HttpPost("confirm")]
    public async Task<ActionResult> Confirm(
        ConfirmStripePaymentRequest request)
    {
        var customerId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(customerId))
            return Unauthorized();

        return await Run(async () =>
        {
            var result = await _stripe.FulfillSessionAsync(
                request.SessionId, customerId);

            return result.Status switch
            {
                FulfillmentStatus.Paid or FulfillmentStatus.AlreadyPaid =>
                    Ok(new
                    {
                        status = "paid",
                        message = "Payment received. Receipt generated.",
                        payment = result.Payment
                    }),

                // Stripe has not finished yet. The webhook will complete it.
                FulfillmentStatus.NotPaid =>
                    Ok(new
                    {
                        status = "pending",
                        message = "Your payment is still being confirmed.",
                        payment = (object?)null
                    }),

                FulfillmentStatus.Forbidden =>
                    StatusCode(403, new { message = "This payment is not yours." }),

                FulfillmentStatus.NotFound =>
                    NotFound(new { message = "Payment not found." }),

                _ =>
                    Conflict(new
                    {
                        message = result.Message ?? "This payment could not be completed."
                    })
            };
        });
    }

    // POST: api/payments/stripe/switch-to-cash
    // The customer changed their mind and will pay cash on delivery.
    [HttpPost("switch-to-cash")]
    public async Task<ActionResult> SwitchToCash(
        CreateStripeSessionRequest request)
    {
        var customerId = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrEmpty(customerId))
            return Unauthorized();

        return await Run(async () =>
        {
            await _stripe.SwitchToCashAsync(request.OrderId, customerId);

            return Ok(new
            {
                message = "This order will be paid in cash on delivery."
            });
        });
    }

    // POST: api/payments/stripe/webhook
    // Stripe calls this when a payment succeeds. It is the dependable way to
    // finish a payment, even if the customer closes the app right after paying.
    [AllowAnonymous]
    [HttpPost("webhook")]
    public async Task<IActionResult> Webhook()
    {
        if (string.IsNullOrWhiteSpace(_options.WebhookSecret))
        {
            _logger.LogError("Stripe webhook called but no webhook secret is set.");
            return StatusCode(503);
        }

        // The signature is checked against the exact raw body.
        var json = await new StreamReader(Request.Body).ReadToEndAsync();

        Event stripeEvent;

        try
        {
            stripeEvent = EventUtility.ConstructEvent(
                json,
                Request.Headers["Stripe-Signature"],
                _options.WebhookSecret,
                throwOnApiVersionMismatch: false);
        }
        catch (StripeException ex)
        {
            _logger.LogWarning(ex, "Rejected a Stripe webhook with a bad signature.");
            return BadRequest();
        }

        if (stripeEvent.Type is "checkout.session.completed"
                             or "checkout.session.async_payment_succeeded" &&
            stripeEvent.Data.Object is Session session)
        {
            try
            {
                await _stripe.FulfillSessionAsync(session.Id, null);
            }
            catch (Exception ex)
            {
                // A 500 makes Stripe try again later.
                _logger.LogError(ex,
                    "Could not complete Stripe session {SessionId}.", session.Id);

                return StatusCode(500);
            }
        }

        return Ok();
    }

    // Turns the service's expected problems into proper HTTP answers.
    private async Task<ActionResult> Run(Func<Task<ActionResult>> action)
    {
        try
        {
            return await action();
        }
        catch (PaymentFlowException ex)
        {
            return StatusCode(ex.StatusCode, new { message = ex.Message });
        }
        catch (StripeException ex)
        {
            _logger.LogError(ex, "Stripe returned an error.");

            return StatusCode(502, new
            {
                message = $"The card payment service returned an error: {ex.StripeError?.Message ?? ex.Message}"
            });
        }
    }
}