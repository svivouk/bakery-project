using System.Security.Claims;
using Platform.IdentityServer.Services;

namespace Platform.IdentityServer.Extensions;

public static class UserClaimsExtensions
{
    public static string? GetUserId(this ClaimsPrincipal principal) =>
        principal.FindFirst(JwtTokenParameters.UserIdClaim)?.Value;
}
