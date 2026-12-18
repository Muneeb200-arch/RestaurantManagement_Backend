using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;

using RestaurantManagement.API.DTOs.Auth;
using RestaurantManagement.API.DTOs.Profile;
using RestaurantManagement.API.Identity;

namespace RestaurantManagement.API.Controllers;

[Route("api/[controller]")]
[ApiController]
public class AuthController(
    UserManager<AppUser> userManager,
    RoleManager<IdentityRole> roleManager,
    IConfiguration configuration) : ControllerBase
{
    private readonly UserManager<AppUser> _userManager = userManager;
    private readonly RoleManager<IdentityRole> _roleManager = roleManager;
    private readonly IConfiguration _configuration = configuration;

    [HttpPost("register")]
    public async Task<IActionResult> Register(RegisterRequestDto dto)
    {
        var email = dto.Email.Trim();

        var existingUser = await _userManager.FindByEmailAsync(email);

        if (existingUser != null)
        {
            return BadRequest(new
            {
                message = "An account with this email already exists."
            });
        }

        const string customerRole = "Customer";

        if (!await _roleManager.RoleExistsAsync(customerRole))
        {
            var roleResult = await _roleManager.CreateAsync(
                new IdentityRole(customerRole)
            );

            if (!roleResult.Succeeded)
            {
                return StatusCode(500, new
                {
                    message = "Unable to create the Customer role.",
                    errors = roleResult.Errors.Select(e => e.Description)
                });
            }
        }

        var user = new AppUser
        {
            FullName = dto.FullName.Trim(),
            Email = email,
            UserName = email
        };

        var result = await _userManager.CreateAsync(user, dto.Password);

        if (!result.Succeeded)
        {
            return BadRequest(new
            {
                message = "Registration failed.",
                errors = result.Errors.Select(e => e.Description)
            });
        }

        var roleAssignment = await _userManager.AddToRoleAsync(
            user,
            customerRole
        );

        if (!roleAssignment.Succeeded)
        {
            await _userManager.DeleteAsync(user);

            return StatusCode(500, new
            {
                message = "Unable to assign the Customer role."
            });
        }

        var response = await GenerateTokenAsync(user);

        return StatusCode(StatusCodes.Status201Created, response);
    }

    // POST: api/auth/create-staff
    [Authorize(Roles = "Admin")]
    [HttpPost("create-staff")]
    public async Task<IActionResult> CreateStaff(CreateStaffRequestDto dto)
    {
        var email = dto.Email.Trim();

        var existingUser = await _userManager.FindByEmailAsync(email);

        if (existingUser != null)
        {
            return BadRequest(new
            {
                message = "An account with this email already exists."
            });
        }

        const string staffRole = "Staff";

        if (!await _roleManager.RoleExistsAsync(staffRole))
        {
            return StatusCode(500, new
            {
                message = "Staff role does not exist."
            });
        }

        var staff = new AppUser
        {
            FullName = dto.FullName.Trim(),
            Email = email,
            UserName = email
        };

        var result = await _userManager.CreateAsync(staff, dto.Password);

        if (!result.Succeeded)
        {
            return BadRequest(new
            {
                message = "Staff account creation failed.",
                errors = result.Errors.Select(e => e.Description)
            });
        }

        var roleResult = await _userManager.AddToRoleAsync(
            staff,
            staffRole
        );

        if (!roleResult.Succeeded)
        {
            await _userManager.DeleteAsync(staff);

            return StatusCode(500, new
            {
                message = "Unable to assign Staff role."
            });
        }

        return StatusCode(StatusCodes.Status201Created, new
        {
            message = "Staff account created successfully.",
            userId = staff.Id,
            fullName = staff.FullName,
            email = staff.Email,
            role = staffRole
        });
    }

    // POST: api/auth/login
    [HttpPost("login")]
    public async Task<IActionResult> Login(LoginRequestDto dto)
    {
        var email = dto.Email.Trim();

        var user = await _userManager.FindByEmailAsync(email);

        if (user == null)
        {
            return Unauthorized(new
            {
                message = "Invalid email or password."
            });
        }

        if (await _userManager.IsLockedOutAsync(user))
        {
            return StatusCode(StatusCodes.Status423Locked, new
            {
                message = "Account temporarily locked. Please try again later."
            });
        }

        var passwordValid = await _userManager.CheckPasswordAsync(
            user,
            dto.Password
        );

        if (!passwordValid)
        {
            await _userManager.AccessFailedAsync(user);

            if (await _userManager.IsLockedOutAsync(user))
            {
                return StatusCode(StatusCodes.Status423Locked, new
                {
                    message = "Account temporarily locked. Please try again later."
                });
            }

            return Unauthorized(new
            {
                message = "Invalid email or password."
            });
        }

        // if (!user.IsActive)
        // {
        //     return StatusCode(StatusCodes.Status403Forbidden, new
        //     {
        //         message = "Your account has been deactivated. Please contact the administrator."
        //     });
        // }

        await _userManager.ResetAccessFailedCountAsync(user);

        var response = await GenerateTokenAsync(user);

        return Ok(response);
    }

    // GET: api/auth/me
    [Authorize]
    [HttpGet("me")]
    public async Task<IActionResult> GetCurrentUser()
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return NotFound(new
            {
                message = "User not found."
            });
        }

        var roles = await _userManager.GetRolesAsync(user);

        return Ok(new
        {
            userId = user.Id,
            fullName = user.FullName,
            email = user.Email,
            roles = roles
        });
    }

    // GET: api/auth/profile
    [Authorize]
    [HttpGet("profile")]
    public async Task<IActionResult> GetProfile()
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return NotFound(new
            {
                message = "User not found."
            });
        }

        var profile = new CustomerProfileResponseDto
        {
            FullName = user.FullName,
            Email = user.Email ?? "",
            Phone = user.PhoneNumber ?? "",
            Address = user.Address ?? ""
        };

        return Ok(profile);
    }

    // PUT: api/auth/profile
    [Authorize]
    [HttpPut("profile")]
    public async Task<IActionResult> UpdateProfile(
        UpdateCustomerProfileDto dto)
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
        {
            return NotFound(new
            {
                message = "User not found."
            });
        }

        user.FullName = dto.FullName.Trim();
        user.PhoneNumber = dto.Phone.Trim();
        user.Address = dto.Address?.Trim();

        var result = await _userManager.UpdateAsync(user);

        if (!result.Succeeded)
        {
            return BadRequest(new
            {
                message = "Profile update failed.",
                errors = result.Errors.Select(e => e.Description)
            });
        }

        return Ok(new CustomerProfileResponseDto
        {
            FullName = user.FullName,
            Email = user.Email ?? "",
            Phone = user.PhoneNumber ?? "",
            Address = user.Address ?? ""
        });
    }

    // GENERATE JWT TOKEN
    private async Task<AuthResponseDto> GenerateTokenAsync(AppUser user)
    {
        var jwtKey = _configuration["Jwt:Key"]
            ?? throw new InvalidOperationException("JWT key is missing.");

        var jwtIssuer = _configuration["Jwt:Issuer"]
            ?? throw new InvalidOperationException("JWT issuer is missing.");

        var jwtAudience = _configuration["Jwt:Audience"]
            ?? throw new InvalidOperationException("JWT audience is missing.");

        var roles = await _userManager.GetRolesAsync(user);

        var claims = new List<Claim>
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id),
            new Claim(JwtRegisteredClaimNames.Email, user.Email ?? ""),
            new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new Claim(ClaimTypes.NameIdentifier, user.Id),
            new Claim(ClaimTypes.Name, user.FullName)
        };

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var key = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(jwtKey)
        );

        var credentials = new SigningCredentials(
            key,
            SecurityAlgorithms.HmacSha256
        );

        var expiration = DateTime.UtcNow.AddHours(1);

        var token = new JwtSecurityToken(
            issuer: jwtIssuer,
            audience: jwtAudience,
            claims: claims,
            expires: expiration,
            signingCredentials: credentials
        );

        var tokenString = new JwtSecurityTokenHandler()
            .WriteToken(token);

        return new AuthResponseDto
        {
            Token = tokenString,
            Expiration = expiration,
            UserId = user.Id,
            FullName = user.FullName,
            Email = user.Email ?? "",
            Roles = roles
        };
    }
}
