using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;
using System.Security.Claims;

using RestaurantManagement.API.Data;
using RestaurantManagement.API.DTOs.Orders;
using RestaurantManagement.API.Models;
using RestaurantManagement.API.Settings;

namespace RestaurantManagement.API.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class OrdersController : ControllerBase
{
    private readonly RestaurantDbContext _context;
    private readonly DeliveryOptions _delivery;

    public OrdersController(
        RestaurantDbContext context,
        IOptionsSnapshot<DeliveryOptions> deliveryOptions)
    {
        _context = context;
        _delivery = deliveryOptions.Value;
    }

    // GET: api/orders
    // Admin and Staff: all orders
    // Customer: only their own orders
    [HttpGet]
    public async Task<ActionResult<IEnumerable<OrderResponseDto>>> GetOrders()
    {
        var query = _context.Orders
            .AsNoTracking()
            .AsQueryable();

        if (User.IsInRole("Customer"))
        {
            var customerId = User.FindFirstValue(
                ClaimTypes.NameIdentifier
            );

            if (string.IsNullOrEmpty(customerId))
                return Unauthorized();

            query = query.Where(o => o.CustomerId == customerId);
        }
        else if (!User.IsInRole("Admin") && !User.IsInRole("Staff"))
        {
            return Forbid();
        }

        var orders = await query
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => new OrderResponseDto
            {
                Id = o.Id,
                OrderNumber = o.OrderNumber,
                CustomerName = o.CustomerName,
                OrderType = o.OrderType,
                Status = o.Status,
                Subtotal = o.TotalAmount - o.DeliveryCharge,
                DeliveryCharge = o.DeliveryCharge,
                TotalAmount = o.TotalAmount,
                CreatedAt = o.CreatedAt,

                Items = o.OrderItems.Select(oi =>
                    new OrderItemResponseDto
                    {
                        Id = oi.Id,
                        MenuItemId = oi.MenuItemId,
                        MenuItemName = oi.MenuItem!.Name,
                        Quantity = oi.Quantity,
                        UnitPrice = oi.UnitPrice,
                        Subtotal = oi.Subtotal
                    }).ToList()
            })
            .ToListAsync();

        return Ok(orders);
    }

    // GET: api/orders/delivery-info
    [HttpGet("delivery-info")]
    public ActionResult GetDeliveryInfo()
    {
        return Ok(new
        {
            fee = _delivery.Fee,
            freeDeliveryThreshold = _delivery.FreeDeliveryThreshold,
            minimumOrderAmount = _delivery.MinimumOrderAmount
        });
    }

    // GET: api/orders/5
    // Customers can only view their own orders.
    [HttpGet("{id:int}")]
    public async Task<ActionResult<OrderResponseDto>> GetOrderById(int id)
    {
        var query = _context.Orders
            .AsNoTracking()
            .Where(o => o.Id == id);

        if (User.IsInRole("Customer"))
        {
            var customerId = User.FindFirstValue(
                ClaimTypes.NameIdentifier
            );

            if (string.IsNullOrEmpty(customerId))
                return Unauthorized();

            query = query.Where(o => o.CustomerId == customerId);
        }
        else if (!User.IsInRole("Admin") && !User.IsInRole("Staff"))
        {
            return Forbid();
        }

        var order = await query
            .Select(o => new OrderResponseDto
            {
                Id = o.Id,
                OrderNumber = o.OrderNumber,
                CustomerName = o.CustomerName,
                OrderType = o.OrderType,
                Status = o.Status,
                Subtotal = o.TotalAmount - o.DeliveryCharge,
                DeliveryCharge = o.DeliveryCharge,
                TotalAmount = o.TotalAmount,
                CreatedAt = o.CreatedAt,

                Items = o.OrderItems.Select(oi =>
                    new OrderItemResponseDto
                    {
                        Id = oi.Id,
                        MenuItemId = oi.MenuItemId,
                        MenuItemName = oi.MenuItem!.Name,
                        Quantity = oi.Quantity,
                        UnitPrice = oi.UnitPrice,
                        Subtotal = oi.Subtotal
                    }).ToList()
            })
            .FirstOrDefaultAsync();

        if (order == null)
        {
            return NotFound(new
            {
                message = "Order not found."
            });
        }

        return Ok(order);
    }

    // POST: api/orders
    // Only authenticated Customers can place orders.
    // A Bill and Pending COD Payment are generated automatically.
    [HttpPost]
    [Authorize(Roles = "Customer")]
    public async Task<ActionResult<OrderResponseDto>> CreateOrder(
        CreateOrderDto dto)
    {
        var customerId = User.FindFirstValue(
            ClaimTypes.NameIdentifier
        );

        if (string.IsNullOrEmpty(customerId))
            return Unauthorized();

        // Validate customer information.
        if (string.IsNullOrWhiteSpace(dto.CustomerName))
        {
            return BadRequest(new
            {
                message = "Customer name is required."
            });
        }

        if (string.IsNullOrWhiteSpace(dto.PhoneNumber))
        {
            return BadRequest(new
            {
                message = "Phone number is required."
            });
        }

        if (dto.Items == null || !dto.Items.Any())
        {
            return BadRequest(new
            {
                message = "An order must contain at least one item."
            });
        }

        if (dto.Items.Any(i => i.Quantity <= 0 || i.Quantity > 100))
        {
            return BadRequest(new
            {
                message = "Item quantities must be between 1 and 100."
            });
        }

        // Validate order type.
        var allowedOrderTypes = new[]
        {
            "DineIn",
            "Takeaway",
            "Delivery"
        };

        if (string.IsNullOrWhiteSpace(dto.OrderType))
        {
            return BadRequest(new
            {
                message = "Order type is required."
            });
        }

        var validOrderType = allowedOrderTypes.FirstOrDefault(
            type => type.Equals(
                dto.OrderType.Trim(),
                StringComparison.OrdinalIgnoreCase
            )
        );

        if (validOrderType == null)
        {
            return BadRequest(new
            {
                message = "Invalid order type.",
                allowedOrderTypes
            });
        }

        // Validate delivery address.
        if (validOrderType == "Delivery" &&
            string.IsNullOrWhiteSpace(dto.DeliveryAddress))
        {
            return BadRequest(new
            {
                message = "Delivery address is required for delivery orders."
            });
        }

        // Combine duplicate menu item IDs.
        var requestedItems = dto.Items
            .GroupBy(i => i.MenuItemId)
            .Select(g => new
            {
                MenuItemId = g.Key,
                Quantity = g.Sum(i => i.Quantity)
            })
            .ToList();

        if (requestedItems.Any(i => i.Quantity > 100))
        {
            return BadRequest(new
            {
                message = "The total quantity of a menu item cannot exceed 100."
            });
        }

        var menuItemIds = requestedItems
            .Select(i => i.MenuItemId)
            .ToList();

        // Retrieve menu items from PostgreSQL.
        var menuItems = await _context.MenuItems
            .Where(m => menuItemIds.Contains(m.Id))
            .ToListAsync();

        if (menuItems.Count != requestedItems.Count)
        {
            return BadRequest(new
            {
                message = "One or more menu items do not exist."
            });
        }

        // Check menu item availability.
        var unavailableItems = menuItems
            .Where(m => !m.IsAvailable)
            .Select(m => m.Name)
            .ToList();

        if (unavailableItems.Count > 0)
        {
            return BadRequest(new
            {
                message = "Some menu items are currently unavailable.",
                items = unavailableItems
            });
        }

        // Work out the items total from database prices.
        var itemsSubtotal = requestedItems.Sum(requested =>
            menuItems.First(m => m.Id == requested.MenuItemId).Price
            * requested.Quantity
        );

        // Delivery orders must reach the minimum order amount.
        if (validOrderType == "Delivery" &&
            _delivery.MinimumOrderAmount > 0 &&
            itemsSubtotal < _delivery.MinimumOrderAmount)
        {
            return BadRequest(new
            {
                message =
                    $"Delivery orders require a minimum order of Rs. {_delivery.MinimumOrderAmount:N0}. " +
                    $"Your items total Rs. {itemsSubtotal:N0}.",
                minimumOrderAmount = _delivery.MinimumOrderAmount
            });
        }

        // The delivery charge applies to delivery orders only.
        // Dine-in and takeaway orders never pay it.
        var deliveryCharge = validOrderType == "Delivery"
            ? _delivery.CalculateCharge(itemsSubtotal)
            : 0m;

        // Start a database transaction.
        // The order, bill and payment must all succeed together.
        await using var transaction =
            await _context.Database.BeginTransactionAsync();

        try
        {

            var nextNumber = await _context.Database
                    .SqlQuery<int>($"SELECT nextval('\"OrderNumberSeq\"')::int AS \"Value\"")
                    .SingleAsync();

            var order = new Order
            {

                OrderNumber = $"ORD-{nextNumber}",

                CustomerName = dto.CustomerName.Trim(),

                CustomerId = customerId,

                PhoneNumber = dto.PhoneNumber.Trim(),

                OrderType = validOrderType,

                DeliveryAddress = string.IsNullOrWhiteSpace(dto.DeliveryAddress)
                    ? null
                    : dto.DeliveryAddress.Trim(),

                SpecialInstructions = string.IsNullOrWhiteSpace(dto.SpecialInstructions)
                    ? null
                    : dto.SpecialInstructions.Trim(),

                Status = "Pending",

                // Saved on the order, so changing the fee later
                // never changes orders that were already placed.
                DeliveryCharge = deliveryCharge,

                CreatedAt = DateTime.UtcNow
            };

            // Add order items and calculate total using database prices.
            foreach (var requestedItem in requestedItems)
            {
                var menuItem = menuItems.First(
                    m => m.Id == requestedItem.MenuItemId
                );

                var subtotal = menuItem.Price * requestedItem.Quantity;

                var orderItem = new OrderItem
                {
                    MenuItemId = menuItem.Id,
                    Quantity = requestedItem.Quantity,
                    UnitPrice = menuItem.Price,
                    Subtotal = subtotal
                };

                order.OrderItems.Add(orderItem);

                order.TotalAmount += subtotal;
            }

            // TotalAmount is the items total plus the delivery charge.
            order.TotalAmount += order.DeliveryCharge;

            _context.Orders.Add(order);

            await _context.SaveChangesAsync();

            var bill = new Bill
            {
                BillNumber = $"BILL-{nextNumber}",

                OrderId = order.Id,

                CustomerName = order.CustomerName,

                PhoneNumber = order.PhoneNumber,

                // Items total only. The delivery charge is the difference
                // between TotalAmount and Subtotal.
                Subtotal = order.TotalAmount - order.DeliveryCharge,

                TotalAmount = order.TotalAmount,

                CreatedAt = DateTime.UtcNow
            };

            foreach (var orderItem in order.OrderItems)
            {
                var menuItem = menuItems.First(
                    m => m.Id == orderItem.MenuItemId
                );

                var billItem = new BillItem
                {
                    ItemName = menuItem.Name,

                    Quantity = orderItem.Quantity,

                    UnitPrice = orderItem.UnitPrice,

                    Subtotal = orderItem.Subtotal
                };

                bill.Items.Add(billItem);
            }

            bill.Payment = new Payment
            {
                Amount = bill.TotalAmount,

                PaymentMethod = "COD",

                Status = "Pending",

                CreatedAt = DateTime.UtcNow
            };

            // Add bill, bill items and payment together.
            _context.Bills.Add(bill);

            await _context.SaveChangesAsync();

            // Commit all database changes.
            await transaction.CommitAsync();

            var response = new OrderResponseDto
            {
                Id = order.Id,
                OrderNumber = order.OrderNumber,
                CustomerName = order.CustomerName,
                OrderType = order.OrderType,
                Status = order.Status,
                Subtotal = order.TotalAmount - order.DeliveryCharge,
                DeliveryCharge = order.DeliveryCharge,
                TotalAmount = order.TotalAmount,
                CreatedAt = order.CreatedAt,

                Items = order.OrderItems.Select(oi =>
                    new OrderItemResponseDto
                    {
                        Id = oi.Id,
                        MenuItemId = oi.MenuItemId,

                        MenuItemName = menuItems.First(
                            m => m.Id == oi.MenuItemId
                        ).Name,

                        Quantity = oi.Quantity,
                        UnitPrice = oi.UnitPrice,
                        Subtotal = oi.Subtotal
                    }).ToList()
            };

            return CreatedAtAction(
                nameof(GetOrderById),
                new { id = order.Id },
                response
            );
        }
        catch
        {
            // If anything fails, undo all changes.
            await transaction.RollbackAsync();

            throw;
        }
    }

    // PATCH: api/orders/5/status
    // Only Admin and Staff can update order status.
    [HttpPatch("{id:int}/status")]
    [Authorize(Roles = "Admin,Staff")]
    public async Task<IActionResult> UpdateOrderStatus(
        int id,
        UpdateOrderStatusDto dto)
    {
        var allowedStatuses = new[]
        {
            "Pending",
            "Confirmed",
            "Preparing",
            "Ready",
            "Completed",
            "Cancelled"
        };

        if (string.IsNullOrWhiteSpace(dto.Status))
        {
            return BadRequest(new
            {
                message = "Order status is required."
            });
        }

        var newStatus = dto.Status.Trim();

        var validStatus = allowedStatuses.FirstOrDefault(
            s => s.Equals(
                newStatus,
                StringComparison.OrdinalIgnoreCase
            )
        );

        if (validStatus == null)
        {
            return BadRequest(new
            {
                message = "Invalid order status.",
                allowedStatuses
            });
        }

        var order = await _context.Orders.FindAsync(id);

        if (order == null)
        {
            return NotFound(new
            {
                message = "Order not found."
            });
        }

        order.Status = validStatus;

        await _context.SaveChangesAsync();

        return Ok(new
        {
            message = "Order status updated successfully.",
            order.Id,
            order.OrderNumber,
            order.Status
        });
    }
}
