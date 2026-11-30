using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Microsoft.Extensions.Hosting;

public static class JwtAuthenticationExtensions
{
    public static TBuilder AddPlatformJwtAuthentication<TBuilder>(this TBuilder builder, string audience)
        where TBuilder : IHostApplicationBuilder
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(audience);
        return builder.AddJwt(audience);
    }
    public static TBuilder AddGatewayJwtAuthentication<TBuilder>(this TBuilder builder)
        where TBuilder : IHostApplicationBuilder => builder.AddJwt(audience: null);

    private static TBuilder AddJwt<TBuilder>(this TBuilder builder, string? audience) where TBuilder : IHostApplicationBuilder
    {
        var authority = builder.Configuration["IdentityServer:Authority"];
        if (string.IsNullOrWhiteSpace(authority))
            throw new InvalidOperationException(
                "Не задано IdentityServer:Authority. Передайте адресу IdentityServer із AppHost (WithAuthority).");

        var isDevelopment = builder.Environment.IsDevelopment();

        builder.Services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.Authority = authority;
                options.MapInboundClaims = false;                 

                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,                         
                    ValidateIssuerSigningKey = true,               
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    ValidateAudience = audience is not null,
                    ValidAudience = audience,
                    ValidTypes = ["at+jwt"],                       
                    NameClaimType = PlatformClaims.UserName,
                    RoleClaimType = PlatformClaims.Role
                };

                if (isDevelopment && Uri.TryCreate(authority, UriKind.Absolute, out var uri) && uri.IsLoopback)
                {
                    options.BackchannelHttpHandler = new HttpClientHandler
                    {
                        ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
                    };
                }
            });

        var authorization = builder.Services.AddAuthorizationBuilder();
        foreach (var scope in PlatformScopes.All)
        {
            authorization.AddPolicy(scope, policy => policy
                .RequireAuthenticatedUser()
                .RequireAssertion(context => context.User.HasScope(scope)));
        }

        authorization.AddPolicy("admin", policy => policy.RequireRole(PlatformRoles.Admin));
        return builder;
    }
}
