using Duende.IdentityServer.EntityFramework.DbContexts;
using IdentityServer.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace IdentityServer.Data;

public static class DatabaseInitializer
{
    public static async Task InitializeAsync(IServiceProvider services, IConfiguration configuration, bool seedDevelopmentData)
    {
        await using var scope = services.CreateAsyncScope();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(DatabaseInitializer));

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
                await scope.ServiceProvider.GetRequiredService<PersistedGrantDbContext>().Database.MigrateAsync();
                await scope.ServiceProvider.GetRequiredService<ConfigurationDbContext>().Database.MigrateAsync();
                logger.LogInformation("IdentityServerDb migrations applied");
                break;
            }
            catch (Exception ex) when (attempt < 5)
            {
                logger.LogWarning(ex, "IdentityServerDb is not ready (attempt {Attempt}/5), retrying", attempt);
                await Task.Delay(TimeSpan.FromSeconds(3 * attempt));
            }
        }

        if (seedDevelopmentData) {
            await ConfigurationSeeder.SeedAsync(
                   scope.ServiceProvider.GetRequiredService<ConfigurationDbContext>(), configuration, logger);
            await SeedTestUserAsync(scope.ServiceProvider, logger);
        }
    }

    private static async Task SeedTestUserAsync(IServiceProvider services, ILogger logger)
    {
        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        if (await users.FindByNameAsync("user") is not null) return;

        var userTest = new ApplicationUser { UserName = "userTest", Email = "user@bakery.com", EmailConfirmed = true };
        var result = await users.CreateAsync(userTest, "User123@!");
        if (result.Succeeded) logger.LogInformation("Development user alice created (password User123!)");
        else logger.LogError("Could not create user alice: {Errors}", string.Join("; ", result.Errors.Select(e => e.Description)));
    }
    private static async Task SeedAdminAsync(IServiceProvider services, ILogger logger) {
        var roles = services.GetRequiredService<RoleManager<IdentityRole>>();
        if (!await roles.RoleExistsAsync("Admin")) await roles.CreateAsync(new IdentityRole("Admin"));

        var users = services.GetRequiredService<UserManager<ApplicationUser>>();
        var admin = await users.FindByNameAsync("admin");
        if (admin is null)
        {
            admin = new ApplicationUser { UserName = "admin", Email = "admin@bakery.com", EmailConfirmed = true };
            var result = await users.CreateAsync(admin, "Admin123@!");
            if (!result.Succeeded)
            {
                logger.LogError("Could not create user admin: {Errors}", string.Join("; ", result.Errors.Select(e => e.Description)));
                return;
            }
        }

        if (!await users.IsInRoleAsync(admin, "Admin")) await users.AddToRoleAsync(admin, "Admin");
        logger.LogInformation("Development user admin ready (password Admin123!, role Admin)");
    }
}
