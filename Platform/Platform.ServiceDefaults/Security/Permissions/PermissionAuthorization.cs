using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace Microsoft.Extensions.Hosting;
public static class PlatformPermissions
{
    public static class Orders
    {
        public const string Read = "orders:read";
        public const string Create = "orders:create";
        public const string Update = "orders:update";
        public const string Delete = "orders:delete";
        public const string Approve = "orders:approve";
    }

    public static class Products
    {
        public const string Read = "products:read";
        public const string Create = "products:create";
        public const string Update = "products:update";
        public const string Delete = "products:delete";
        public const string Publish = "products:publish";
    }

    public static class Payments
    {
        public const string Read = "payments:read";
        public const string Process = "payments:process";
        public const string Refund = "payments:refund";
    }

    public static readonly string[] All =
    [
        Orders.Read, Orders.Create, Orders.Update, Orders.Delete, Orders.Approve,
        Products.Read, Products.Create, Products.Update, Products.Delete, Products.Publish,
        Payments.Read, Payments.Process, Payments.Refund
    ];
}

public sealed record PermissionRequirement(string Permission) : IAuthorizationRequirement;

[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
public sealed class RequirePermissionAttribute(string permission) : AuthorizeAttribute(permission)
{
    public string Permission { get; } = permission;
}
public sealed class PermissionAuthorizationHandler : AuthorizationHandler<PermissionRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, PermissionRequirement requirement)
    {
        if (PermissionClaims.Read(context.User).Contains(requirement.Permission))
            context.Succeed(requirement);

        return Task.CompletedTask;     
    }
}

public static class PermissionClaims
{
    public const string PermissionsClaim = "permissions";
    public const string AuthorizationClaim = "authorization";

    public static HashSet<string> Read(ClaimsPrincipal user)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);

        foreach (var claim in user.FindAll(PermissionsClaim)) ReadPermissionsClaim(claim.Value, result);
        foreach (var claim in user.FindAll(AuthorizationClaim)) ReadAuthorizationClaim(claim.Value, result);

        return result;
    }

    private static void ReadPermissionsClaim(string value, HashSet<string> result)
    {
        var text = value.TrimStart();
        if (!text.StartsWith('{') && !text.StartsWith('['))
        {
            result.Add(value);                                   
            return;
        }

        try
        {
            using var document = JsonDocument.Parse(value);
            var root = document.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                foreach (var server in root.EnumerateObject()) AddStrings(server.Value, result);
            }
            else
            {
                AddStrings(root, result);
            }
        }
        catch (JsonException)
        {
            // некоректний claim = немає permissions
        }
    }

    private static void ReadAuthorizationClaim(string value, HashSet<string> result)
    {
        try
        {
            using var document = JsonDocument.Parse(value);
            if (!document.RootElement.TryGetProperty("permissions", out var permissions)
                || permissions.ValueKind != JsonValueKind.Array) return;

            foreach (var permission in permissions.EnumerateArray())
            {
                if (permission.TryGetProperty("scopes", out var scopes)) AddStrings(scopes, result);
            }
        }
        catch (JsonException)
        {
        }
    }

    private static void AddStrings(JsonElement element, HashSet<string> result)
    {
        if (element.ValueKind != JsonValueKind.Array) return;
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.GetString() is { } scope) result.Add(scope);
        }
    }
}

public static class PermissionExtensions
{
    /// <summary>Політика на кожен permission (імена з PlatformPermissions.All) і обробник вимог.</summary>
    public static TBuilder AddPlatformPermissions<TBuilder>(this TBuilder builder) where TBuilder : IHostApplicationBuilder
    {
        var authorization = builder.Services.AddAuthorizationBuilder();
        foreach (var permission in PlatformPermissions.All)
        {
            authorization.AddPolicy(permission, policy => policy
                .RequireAuthenticatedUser()
                .AddRequirements(new PermissionRequirement(permission)));
        }

        builder.Services.AddSingleton<IAuthorizationHandler, PermissionAuthorizationHandler>();
        return builder;
    }
}
