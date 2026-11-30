using Duende.IdentityServer.EntityFramework.DbContexts;
using Duende.IdentityServer.EntityFramework.Mappers;
using Microsoft.EntityFrameworkCore;
namespace IdentityServer.Data;

public static class ConfigurationSeeder
{
    public static async Task SeedAsync(
        ConfigurationDbContext db, IConfiguration configuration, ILogger logger, CancellationToken ct = default)
    {
        var identityResources = Config.IdentityResources.ToList();
        var apiScopes = Config.ApiScopes.ToList();
        var apiResources = Config.ApiResources.ToList();
        var clients = Config.Clients(configuration).ToList();

        var identityResourceNames = identityResources.Select(r => r.Name).ToList();
        var apiScopeNames = apiScopes.Select(s => s.Name).ToList();
        var apiResourceNames = apiResources.Select(r => r.Name).ToList();
        var clientIds = clients.Select(c => c.ClientId).ToList();

        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        await db.IdentityResources.Where(r => identityResourceNames.Contains(r.Name)).ExecuteDeleteAsync(ct);
        await db.ApiScopes.Where(s => apiScopeNames.Contains(s.Name)).ExecuteDeleteAsync(ct);
        await db.ApiResources.Where(r => apiResourceNames.Contains(r.Name)).ExecuteDeleteAsync(ct);
        await db.Clients.Where(c => clientIds.Contains(c.ClientId)).ExecuteDeleteAsync(ct);

        db.IdentityResources.AddRange(identityResources.Select(r => r.ToEntity()));
        db.ApiScopes.AddRange(apiScopes.Select(s => s.ToEntity()));
        db.ApiResources.AddRange(apiResources.Select(r => r.ToEntity()));
        db.Clients.AddRange(clients.Select(c => c.ToEntity()));

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        logger.LogInformation(
            "IdentityServer configuration seeded: {IdentityResources} identity resources, {ApiScopes} API scopes, {ApiResources} API resources, {Clients} clients",
            identityResources.Count, apiScopes.Count, apiResources.Count, clients.Count);
    }
}

