using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using RestaurantManagement.API.Data;
using RestaurantManagement.API.DTOs.MenuItems;
using RestaurantManagement.API.Models;
using Microsoft.AspNetCore.Authorization;

namespace RestaurantManagement.API.Controllers;

[Authorize]
[ApiController]
[Route("api/[controller]")]
public class MenuItemsController : ControllerBase
{
    private readonly RestaurantDbContext _context;

    public MenuItemsController(RestaurantDbContext context)
    {
        _context = context;
    }

    // GET: api/menuitems
    [HttpGet]
    public async Task<ActionResult<IEnumerable<MenuItemResponseDto>>> GetMenuItems()
    {
        var menuItems = await _context.MenuItems
            .AsNoTracking()
            .Select(m => new MenuItemResponseDto
            {
                Id = m.Id,
                Name = m.Name,
                Description = m.Description,
                Price = m.Price,
                ImageUrl = m.ImageUrl,
                IsAvailable = m.IsAvailable,
                CategoryId = m.CategoryId,
                CategoryName = m.Category!.Name
            })
            .ToListAsync();

        return Ok(menuItems);
    }

    // GET: api/menuitems/5
    [HttpGet("{id:int}")]
    public async Task<ActionResult<MenuItemResponseDto>> GetMenuItemById(int id)
    {
        var menuItem = await _context.MenuItems
            .AsNoTracking()
            .Where(m => m.Id == id)
            .Select(m => new MenuItemResponseDto
            {
                Id = m.Id,
                Name = m.Name,
                Description = m.Description,
                Price = m.Price,
                ImageUrl = m.ImageUrl,
                IsAvailable = m.IsAvailable,
                CategoryId = m.CategoryId,
                CategoryName = m.Category!.Name
            })
            .FirstOrDefaultAsync();

        if (menuItem == null)
        {
            return NotFound(new
            {
                message = "Menu item not found."
            });
        }

        return Ok(menuItem);
    }

    // GET: api/menuitems/category/2
    [HttpGet("category/{categoryId:int}")]
    public async Task<ActionResult<IEnumerable<MenuItemResponseDto>>> GetMenuItemsByCategory(
        int categoryId)
    {
        var categoryExists = await _context.Categories
            .AnyAsync(c => c.Id == categoryId);

        if (!categoryExists)
        {
            return NotFound(new
            {
                message = "Category not found."
            });
        }

        var menuItems = await _context.MenuItems
            .AsNoTracking()
            .Where(m => m.CategoryId == categoryId)
            .Select(m => new MenuItemResponseDto
            {
                Id = m.Id,
                Name = m.Name,
                Description = m.Description,
                Price = m.Price,
                ImageUrl = m.ImageUrl,
                IsAvailable = m.IsAvailable,
                CategoryId = m.CategoryId,
                CategoryName = m.Category!.Name
            })
            .ToListAsync();

        return Ok(menuItems);
    }

    // POST: api/menuitems
    [Authorize(Roles = "Admin")]
    [HttpPost]
    public async Task<ActionResult<MenuItemResponseDto>> CreateMenuItem(
        CreateMenuItemDto dto)
    {
        var categoryExists = await _context.Categories
            .AnyAsync(c => c.Id == dto.CategoryId);

        if (!categoryExists)
        {
            return BadRequest(new
            {
                message = "The selected category does not exist."
            });
        }

        var menuItem = new MenuItem
        {
            Name = dto.Name.Trim(),
            Description = dto.Description?.Trim(),
            Price = dto.Price,
            ImageUrl = dto.ImageUrl?.Trim(),
            CategoryId = dto.CategoryId,
            IsAvailable = true
        };

        _context.MenuItems.Add(menuItem);

        await _context.SaveChangesAsync();

        var response = await _context.MenuItems
            .AsNoTracking()
            .Where(m => m.Id == menuItem.Id)
            .Select(m => new MenuItemResponseDto
            {
                Id = m.Id,
                Name = m.Name,
                Description = m.Description,
                Price = m.Price,
                ImageUrl = m.ImageUrl,
                IsAvailable = m.IsAvailable,
                CategoryId = m.CategoryId,
                CategoryName = m.Category!.Name
            })
            .FirstAsync();

        return CreatedAtAction(
            nameof(GetMenuItemById),
            new { id = menuItem.Id },
            response
        );
    }

    // PUT: api/menuitems/5
    [Authorize(Roles = "Admin")]
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateMenuItem(
        int id,
        UpdateMenuItemDto dto)
    {
        var menuItem = await _context.MenuItems.FindAsync(id);

        if (menuItem == null)
        {
            return NotFound(new
            {
                message = "Menu item not found."
            });
        }

        var categoryExists = await _context.Categories
            .AnyAsync(c => c.Id == dto.CategoryId);

        if (!categoryExists)
        {
            return BadRequest(new
            {
                message = "The selected category does not exist."
            });
        }

        menuItem.Name = dto.Name.Trim();
        menuItem.Description = dto.Description?.Trim();
        menuItem.Price = dto.Price;
        menuItem.ImageUrl = dto.ImageUrl?.Trim();
        menuItem.CategoryId = dto.CategoryId;

        await _context.SaveChangesAsync();

        return NoContent();
    }

    // PATCH: api/menuitems/5/availability
    [HttpPatch("{id:int}/availability")]
    public async Task<IActionResult> UpdateAvailability(
        int id,
        UpdateMenuItemAvailabilityDto dto)
    {
        var menuItem = await _context.MenuItems.FindAsync(id);

        if (menuItem == null)
        {
            return NotFound(new
            {
                message = "Menu item not found."
            });
        }

        menuItem.IsAvailable = dto.IsAvailable;

        await _context.SaveChangesAsync();

        return Ok(new
        {
            message = "Menu item availability updated successfully.",
            menuItem.Id,
            menuItem.Name,
            menuItem.IsAvailable
        });
    }

    // DELETE: api/menuitems/5
    [Authorize(Roles = "Admin")]
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteMenuItem(int id)
    {
        var menuItem = await _context.MenuItems.FindAsync(id);

        if (menuItem == null)
        {
            return NotFound(new
            {
                message = "Menu item not found."
            });
        }

        var isUsedInOrders = await _context.OrderItems
            .AnyAsync(oi => oi.MenuItemId == id);

        if (isUsedInOrders)
        {
            return Conflict(new
            {
                message = "Cannot delete this menu item because it is already used in an order."
            });
        }

        _context.MenuItems.Remove(menuItem);

        await _context.SaveChangesAsync();

        return NoContent();
    }
}