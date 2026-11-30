using System.Security.Claims;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Microsoft.Extensions.Hosting;

public static class WhoAmIEndpoint
{
    /// Діагностичний endpoint показує, що сервіс бачить у токені та заголовках.
    public static IEndpointRouteBuilder MapPlatformWhoAmI(this IEndpointRouteBuilder app, string path)
    {
        app.MapGet(path, (ClaimsPrincipal user, HttpRequest request) => Results.Ok(new
        {
            authenticated = user.Identity?.IsAuthenticated ?? false,
            sub = user.GetUserId(),
            clientId = user.GetClientId(),
            isMachine = user.IsMachine(),
            scopes = user.FindAll(PlatformClaims.Scope).Select(c => c.Value).ToArray(),
            audiences = user.FindAll("aud").Select(c => c.Value).ToArray(),
            roles = user.FindAll(PlatformClaims.Role).Select(c => c.Value).ToArray(),
            headerXUserId = request.Headers["X-User-Id"].ToString(),
            headerXClientId = request.Headers["X-Client-Id"].ToString()
        })).RequireAuthorization();

        return app;
    }
}
