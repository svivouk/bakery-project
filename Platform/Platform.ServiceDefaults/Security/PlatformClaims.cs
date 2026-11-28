using System.Security.Claims;

namespace Microsoft.Extensions.Hosting;

/// <summary>Імена claims у JWT (видає Platform.IdentityServer) і ролі системи.</summary>
public static class PlatformClaims
{
    public const string UserId = "sub";
    public const string UserName = "unique_name";
    public const string Email = "email";
    public const string Role = "role";
}

public static class PlatformRoles
{
    public const string Admin = "Admin";
    public const string User = "User";
}

public static class PlatformPrincipalExtensions
{
    /// <summary>Ідентифікатор користувача з claim "sub".</summary>
    public static string? GetUserId(this ClaimsPrincipal principal) => principal.FindFirst(PlatformClaims.UserId)?.Value;

    /// <summary>Те саме як Guid (Identity за замовчуванням видає ідентифікатори у вигляді GUID).</summary>
    public static Guid? GetUserGuid(this ClaimsPrincipal principal) =>
        Guid.TryParse(principal.GetUserId(), out var id) ? id : null;

    public static string? GetEmail(this ClaimsPrincipal principal) => principal.FindFirst(PlatformClaims.Email)?.Value;

    public static bool IsAdmin(this ClaimsPrincipal principal) => principal.IsInRole(PlatformRoles.Admin);
}
