using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Microsoft.Extensions.Hosting;

public static class KeycloakAuthenticationExtensions
{
    public static TBuilder AddPlatformKeycloakAuthentication<TBuilder>(this TBuilder builder, string audience)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(audience);
        return builder.AddKeycloakJwt(audience);
    }
    public static TBuilder AddGatewayKeycloakAuthentication<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder => builder.AddKeycloakJwt(audience: null);

    private static TBuilder AddKeycloakJwt<TBuilder>(this TBuilder builder, string? audience) where TBuilder : IHostApplicationBuilder
    {
        var authority = builder.Configuration["Keycloak:Authority"];
        if (string.IsNullOrWhiteSpace(authority))
            throw new InvalidOperationException("Не задано Keycloak:Authority. Додайте в AppHost .WithKeycloakAuthority().");

        var isDevelopment = builder.Environment.IsDevelopment();
        var requireHttps = builder.Configuration.GetValue("Keycloak:RequireHttpsMetadata", true);

        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = authority;
                options.RequireHttpsMetadata = requireHttps;
                options.MapInboundClaims = false;           

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateIssuerSigningKey = true,
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    ValidateAudience = audience is not null,
                    ValidAudience = audience,
                    NameClaimType = "preferred_username"
                };

                if (isDevelopment && Uri.TryCreate(authority, UriKind.Absolute, out var uri) && uri.IsLoopback)
                {
                    options.BackchannelHttpHandler = new HttpClientHandler
                    {
                        ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
                    };
                }
            });

        return builder;
    }
}

public static class KeycloakPrincipalExtensions
{
    public static string? GetSubject(this ClaimsPrincipal user) => user.FindFirst("sub")?.Value;

    public static string? GetAuthorizedParty(this ClaimsPrincipal user) => user.FindFirst("azp")?.Value;

    public static string? GetEmailAddress(this ClaimsPrincipal user) => user.FindFirst("email")?.Value;
    public static bool IsServiceAccount(this ClaimsPrincipal user) =>
        user.FindFirst("clientId") is not null
        || (user.FindFirst("preferred_username")?.Value.StartsWith("service-account-", StringComparison.Ordinal) ?? false);

    public static IReadOnlySet<string> GetRealmRoles(this ClaimsPrincipal user)
    {
        var roles = new HashSet<string>(StringComparer.Ordinal);
        if (user.FindFirst("realm_access")?.Value is not { } json) return roles;

        try
        {
            using var document = JsonDocument.Parse(json);
            if (document.RootElement.TryGetProperty("roles", out var array) && array.ValueKind == JsonValueKind.Array)
            {
                foreach (var role in array.EnumerateArray())
                    if (role.GetString() is { } name) roles.Add(name);
            }
        }
        catch (JsonException)
        {
        }

        return roles;
    }

    public static bool IsStaff(this ClaimsPrincipal user)
    {
        if (user.IsServiceAccount()) return true;
        var roles = user.GetRealmRoles();
        return roles.Contains("admin") || roles.Contains("manager");
    }
}
