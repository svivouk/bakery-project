using Microsoft.AspNetCore.Identity;
using Platform.IdentityServer.Models;

namespace Platform.IdentityServer.Data;

public static class IdentitySeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration)
    {
        await using var scope = services.CreateAsyncScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(IdentitySeeder));

        foreach (var role in AppRoles.All)
        {
            if (await roles.RoleExistsAsync(role)) continue;

            var created = await roles.CreateAsync(new IdentityRole(role));
            if (!created.Succeeded)
                throw new InvalidOperationException($"Не вдалося створити роль {role}: {string.Join("; ", created.Errors.Select(e => e.Description))}");
            logger.LogInformation("Role {Role} created", role);
        }

        var section = configuration.GetSection("SeedAdmin");
        var email = section["Email"];
        var password = section["Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password)) return;

        if (await users.FindByEmailAsync(email) is not null) return;

        var admin = new ApplicationUser
        {
            UserName = section["UserName"] ?? "admin",
            Email = email,
            EmailConfirmed = true                       
        };

        var result = await users.CreateAsync(admin, password);
        if (!result.Succeeded)
        {
            logger.LogError("Could not create seed admin: {Errors}", string.Join("; ", result.Errors.Select(e => e.Description)));
            return;
        }

        await users.AddToRolesAsync(admin, [AppRoles.Admin, AppRoles.User]);
        logger.LogInformation("Seed admin {Email} created", email);
    }
}
