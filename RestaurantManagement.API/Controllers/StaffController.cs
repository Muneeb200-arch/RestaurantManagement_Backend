using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using RestaurantManagement.API.DTOs.Staff;
using RestaurantManagement.API.Identity;

namespace RestaurantManagement.API.Controllers;

[Authorize(Roles = "Admin")]
[ApiController]
[Route("api/[controller]")]
public class StaffController : ControllerBase
{
    private readonly UserManager<AppUser> _userManager;

    public StaffController(UserManager<AppUser> userManager)
    {
        _userManager = userManager;
    }

    // GET: api/staff
    [HttpGet]
    public async Task<IActionResult> GetAllStaff()
    {
        var staffMembers = await _userManager.GetUsersInRoleAsync("Staff");

        var response = staffMembers.Select(staff => new
        {
            id = staff.Id,
            fullName = staff.FullName,
            email = staff.Email,
            phone = staff.PhoneNumber,
            role = "Staff",
            isActive = staff.IsActive
        });

        return Ok(response);
    }

    // GET: api/staff/{id}
    [HttpGet("{id}")]
    public async Task<IActionResult> GetStaffById(string id)
    {
        var staff = await FindStaffAsync(id);

        if (staff == null)
        {
            return NotFound(new { message = "Staff member not found." });
        }

        return Ok(new
        {
            id = staff.Id,
            fullName = staff.FullName,
            email = staff.Email,
            phone = staff.PhoneNumber,
            role = "Staff",
            isActive = staff.IsActive
        });
    }

    // PUT: api/staff/{id}
    [HttpPut("{id}")]
    public async Task<IActionResult> UpdateStaff(
        string id,
        UpdateStaffRequestDto dto)
    {
        var staff = await FindStaffAsync(id);

        if (staff == null)
        {
            return NotFound(new { message = "Staff member not found." });
        }

        var email = dto.Email.Trim();
        var existingUser = await _userManager.FindByEmailAsync(email);

        if (existingUser != null && existingUser.Id != staff.Id)
        {
            return BadRequest(new
            {
                message = "Another account already uses this email."
            });
        }

        staff.FullName = dto.FullName.Trim();
        staff.Email = email;
        staff.UserName = email;
        staff.PhoneNumber = string.IsNullOrWhiteSpace(dto.PhoneNumber)
            ? null
            : dto.PhoneNumber.Trim();

        var result = await _userManager.UpdateAsync(staff);

        if (!result.Succeeded)
        {
            return BadRequest(new
            {
                message = "Unable to update staff account.",
                errors = result.Errors.Select(error => error.Description)
            });
        }

        return Ok(new
        {
            message = "Staff account updated successfully.",
            id = staff.Id,
            fullName = staff.FullName,
            email = staff.Email,
            phone = staff.PhoneNumber,
            role = "Staff",
            isActive = staff.IsActive
        });
    }

    // PATCH: api/staff/{id}/status
    [HttpPatch("{id}/status")]
    public async Task<IActionResult> UpdateStaffStatus(
        string id,
        UpdateStaffStatusRequestDto dto)
    {
        var staff = await FindStaffAsync(id);

        if (staff == null)
        {
            return NotFound(new { message = "Staff member not found." });
        }

        staff.IsActive = dto.IsActive;

        var result = await _userManager.UpdateAsync(staff);

        if (!result.Succeeded)
        {
            return BadRequest(new
            {
                message = "Unable to update staff account status.",
                errors = result.Errors.Select(error => error.Description)
            });
        }

        return Ok(new
        {
            message = dto.IsActive
                ? "Staff account activated successfully."
                : "Staff account deactivated successfully.",
            id = staff.Id,
            isActive = staff.IsActive
        });
    }

    // DELETE: api/staff/{id}
    [HttpDelete("{id}")]
    public async Task<IActionResult> DeleteStaff(string id)
    {
        var staff = await FindStaffAsync(id);

        if (staff == null)
        {
            return NotFound(new { message = "Staff member not found." });
        }

        var result = await _userManager.DeleteAsync(staff);

        if (!result.Succeeded)
        {
            return BadRequest(new
            {
                message = "Unable to delete staff account.",
                errors = result.Errors.Select(error => error.Description)
            });
        }

        return Ok(new
        {
            message = "Staff account deleted successfully.",
            userId = id
        });
    }

    // Find a user only if they have the Staff role
    private async Task<AppUser?> FindStaffAsync(string id)
    {
        var user = await _userManager.FindByIdAsync(id);

        if (user == null)
        {
            return null;
        }

        var isStaff = await _userManager.IsInRoleAsync(user, "Staff");

        return isStaff ? user : null;
    }
}
