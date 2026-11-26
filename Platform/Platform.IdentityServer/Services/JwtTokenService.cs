using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Platform.IdentityServer.Models;
using Platform.IdentityServer.Options;

namespace Platform.IdentityServer.Services;

public sealed class JwtTokenService(IOptions<JwtSettings> options, TimeProvider time) : IJwtTokenService
{
    private readonly JwtSettings _settings = options.Value;

    private static readonly JwtSecurityTokenHandler Handler = new() { MapInboundClaims = false };

    public AccessToken GenerateAccessToken(ApplicationUser user, IEnumerable<string> roles)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var expires = now.AddMinutes(_settings.AccessTokenMinutes);

        var claims = new List<Claim>
        {
            new(JwtTokenParameters.UserIdClaim, user.Id),
            new(JwtTokenParameters.NameClaim, user.UserName!),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())     
        };
        if (!string.IsNullOrEmpty(user.Email))
            claims.Add(new Claim(JwtRegisteredClaimNames.Email, user.Email));
        claims.AddRange(roles.Select(r => new Claim(JwtTokenParameters.RoleClaim, r)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_settings.SecretKey));
        var token = new JwtSecurityToken(
            issuer: _settings.Issuer,
            audience: _settings.Audience,
            claims: claims,
            notBefore: now,
            expires: expires,
            signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

        return new AccessToken(Handler.WriteToken(token), expires);
    }

    public string GenerateRefreshToken() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(64));

    public ClaimsPrincipal? ValidateToken(string token, bool validateLifetime = true)
    {
        var parameters = JwtTokenParameters.Create(_settings);
        parameters.ValidateLifetime = validateLifetime;

        try
        {
            return Handler.ValidateToken(token, parameters, out _);
        }
        catch (Exception ex) when (ex is SecurityTokenException or ArgumentException)
        {
            return null;       // підпис, issuer, audience, термін дії або формат не пройшли перевірку
        }
    }

    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();
}
