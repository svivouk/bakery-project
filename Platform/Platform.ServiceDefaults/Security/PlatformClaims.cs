using System.Security.Claims;

namespace Microsoft.Extensions.Hosting;
public static class PlatformClaims
{
    public const string UserId = "sub";          
    public const string ClientId = "client_id";  
    public const string UserName = "name";
    public const string Email = "email";
    public const string Role = "role";
    public const string Scope = "scope";
}

public static class PlatformRoles
{
    public const string Admin = "Admin";
    public const string User = "User";
}


public static class PlatformPrincipalExtensions
{
    public static string? GetUserId(this ClaimsPrincipal principal) => principal.FindFirst(PlatformClaims.UserId)?.Value;

    public static Guid? GetUserGuid(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.GetUserId(), out var id) ? id : null;

    public static string? GetEmail(this ClaimsPrincipal principal) => principal.FindFirst(PlatformClaims.Email)?.Value;

    public static string? GetClientId(this ClaimsPrincipal principal) => principal.FindFirst(PlatformClaims.ClientId)?.Value;

    public static bool IsAdmin(this ClaimsPrincipal principal) => principal.IsInRole(PlatformRoles.Admin);

    public static bool IsMachine(this ClaimsPrincipal principal) =>
        principal.GetUserId() is null && principal.GetClientId() is not null;

    public static bool HasScope(this ClaimsPrincipal principal, string scope) =>
        principal.FindAll(PlatformClaims.Scope)
            .SelectMany(c => c.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Contains(scope, StringComparer.Ordinal);
}

public static class PlatformScopes
{
    public const string OrdersRead = "orders.read";
    public const string OrdersWrite = "orders.write";
    public const string ProductsRead = "products.read";
    public const string ProductsWrite = "products.write";
    public const string ReviewsRead = "reviews.read";
    public const string ReviewsWrite = "reviews.write";

    public static readonly string[] All = [OrdersRead, OrdersWrite, ProductsRead, ProductsWrite, ReviewsRead, ReviewsWrite];
}