using DemoMVC.Models;
using DemoMVC.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace DemoMVC.Data;

public static class DbInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration configuration)
    {
        using var scope = services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        await dbContext.Database.MigrateAsync();
        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var catalog = scope.ServiceProvider.GetRequiredService<PermissionCatalog>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>()
            .CreateLogger("DemoMVC.IdentityInitialization");

        foreach (var roleName in new[] { "Admin", "NhanVien" })
        {
            if (await roleManager.RoleExistsAsync(roleName))
            {
                continue;
            }

            var result = await roleManager.CreateAsync(new IdentityRole(roleName));
            EnsureSucceeded(result, $"creating role {roleName}");
        }

        var adminRole = await roleManager.FindByNameAsync("Admin")
            ?? throw new InvalidOperationException("The Admin role could not be created.");
        var currentClaims = await roleManager.GetClaimsAsync(adminRole);
        foreach (var permission in catalog.All)
        {
            if (currentClaims.Any(claim =>
                    claim.Type == PermissionClaim.Type && claim.Value == permission.Value))
            {
                continue;
            }

            var result = await roleManager.AddClaimAsync(
                adminRole,
                new System.Security.Claims.Claim(PermissionClaim.Type, permission.Value));
            EnsureSucceeded(result, $"seeding permission {permission.Value}");
        }

        var adminEmail = configuration["SeedAdmin:Email"] ?? "admin@ptpmql.com";
        var admin = await userManager.FindByEmailAsync(adminEmail);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true
            };

            var password = configuration["SeedAdmin:Password"];
            var result = string.IsNullOrWhiteSpace(password)
                ? await userManager.CreateAsync(admin)
                : await userManager.CreateAsync(admin, password);
            EnsureSucceeded(result, "creating the configured administrator account");
        }
        else
        {
            var password = configuration["SeedAdmin:Password"];
            if (!string.IsNullOrWhiteSpace(password) && string.IsNullOrEmpty(admin.PasswordHash))
            {
                var passwordResult = await userManager.AddPasswordAsync(admin, password);
                EnsureSucceeded(passwordResult, "setting the configured administrator password");
            }

            if (!admin.EmailConfirmed)
            {
                admin.EmailConfirmed = true;
                var result = await userManager.UpdateAsync(admin);
                EnsureSucceeded(result, "confirming the administrator account");
            }
        }

        if (string.IsNullOrWhiteSpace(configuration["SeedAdmin:Password"]))
        {
            logger.LogWarning(
                "The seeded administrator has no password. Set SeedAdmin__Password in the environment to enable password sign-in.");
        }

        if (!await userManager.IsInRoleAsync(admin, "Admin"))
        {
            var result = await userManager.AddToRoleAsync(admin, "Admin");
            EnsureSucceeded(result, "assigning the administrator role");
        }
    }

    private static void EnsureSucceeded(IdentityResult result, string operation)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join("; ", result.Errors.Select(error => error.Description));
            throw new InvalidOperationException($"Identity initialization failed while {operation}: {errors}");
        }
    }
}
