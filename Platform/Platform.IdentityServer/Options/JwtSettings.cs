using System.ComponentModel.DataAnnotations;

namespace Platform.IdentityServer.Options;

public sealed class JwtSettings
{
    public const string SectionName = "Jwt";

    [Required] public string Issuer { get; set; } = string.Empty;

    [Required] public string Audience { get; set; } = string.Empty;

    [Required, MinLength(32, ErrorMessage = "Jwt:SecretKey має містити щонайменше 32 символи.")]
    public string SecretKey { get; set; } = string.Empty;

    [Range(1, 1440)] public int AccessTokenMinutes { get; set; } = 15;

    [Range(1, 90)] public int RefreshTokenDays { get; set; } = 7;
}
