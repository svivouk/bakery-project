using System.Text;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Platform.IdentityServer.Options;

namespace Platform.IdentityServer.Services;
public static class JwtTokenParameters
{
    public const string RoleClaim = "role";
    public const string NameClaim = JwtRegisteredClaimNames.UniqueName;
    public const string UserIdClaim = JwtRegisteredClaimNames.Sub;

    public static TokenValidationParameters Create(JwtSettings jwt) => new()
    {
        ValidateIssuer = true,
        ValidIssuer = jwt.Issuer,
        ValidateAudience = true,
        ValidAudience = jwt.Audience,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SecretKey)),
        ValidAlgorithms = [SecurityAlgorithms.HmacSha256],     
        ValidateLifetime = true,
        ClockSkew = TimeSpan.FromSeconds(30),                 

        NameClaimType = NameClaim,
        RoleClaimType = RoleClaim
    };
}
