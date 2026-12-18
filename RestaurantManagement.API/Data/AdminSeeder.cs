
using Microsoft.AspNetCore.Identity;
using RestaurantManagement.API.Identity;

namespace RestaurantManagement.API.Data;

public static class AdminSeeder
{
    public static async Task SeedAdminAsync(
        IServiceProvider serviceProvider,
        IConfiguration configuration)
    {
        using var scope = serviceProvider.CreateScope();

        var userManager = scope.ServiceProvider
            .GetRequiredService<UserManager<AppUser>>();

        // Read Admin credentials from configuration
        var fullName = configuration["Admin:FullName"];
        var email = configuration["Admin:Email"];
        var password = configuration["Admin:Password"];

        if (string.IsNullOrWhiteSpace(fullName) ||
            string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "Admin credentials are missing from configuration."
            );
        }

        // Check whether the Admin account already exists
        var existingAdmin = await userManager.FindByEmailAsync(email);

        if (existingAdmin != null)
        {
            // Ensure the existing account has the Admin role
            if (!await userManager.IsInRoleAsync(existingAdmin, "Admin"))
            {
                var roleResult = await userManager.AddToRoleAsync(
                    existingAdmin,
                    "Admin"
                );

                if (!roleResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        "Unable to assign the Admin role."
                    );
                }
            }

            return;
        }

        // Create the initial Admin account
        var admin = new AppUser
        {
            FullName = fullName,
            Email = email,
            UserName = email,
            EmailConfirmed = true
        };

        var result = await userManager.CreateAsync(admin, password);

        if (!result.Succeeded)
        {
            var errors = string.Join(
                ", ",
                result.Errors.Select(e => e.Description)
            );

            throw new InvalidOperationException(
                $"Unable to create Admin account: {errors}"
            );
        }

        // Assign Admin role
        var roleAssignment = await userManager.AddToRoleAsync(
            admin,
            "Admin"
        );

        if (!roleAssignment.Succeeded)
        {
            await userManager.DeleteAsync(admin);

            throw new InvalidOperationException(
                "Unable to assign the Admin role."
            );
        }
    }
}
