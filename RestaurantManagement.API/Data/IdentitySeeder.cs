
using Microsoft.AspNetCore.Identity;

namespace RestaurantManagement.API.Data;

public static class IdentitySeeder
{
    public static async Task SeedRolesAsync(
        IServiceProvider serviceProvider)
    {
        using var scope = serviceProvider.CreateScope();

        var roleManager = scope.ServiceProvider
            .GetRequiredService<RoleManager<IdentityRole>>();

        string[] roles =
        {
            "Admin",
            "Staff",
            "Customer"
        };

        foreach (var role in roles)
        {
            // Check whether the role already exists
            bool roleExists = await roleManager.RoleExistsAsync(role);

            if (!roleExists)
            {
                var result = await roleManager.CreateAsync(
                    new IdentityRole(role)
                );

                if (!result.Succeeded)
                {
                    var errors = string.Join(
                        ", ",
                        result.Errors.Select(e => e.Description)
                    );

                    throw new InvalidOperationException(
                        $"Failed to create role '{role}': {errors}"
                    );
                }
            }
        }
    }
}
