using Platform.IdentityServer.Models;

namespace Platform.IdentityServer.Services;

public sealed record TokenPair(AccessToken Access, string RefreshToken, DateTime RefreshExpiresAtUtc, ApplicationUser User, IReadOnlyList<string> Roles);

public sealed record RefreshTokenInfo(
    Guid Id, DateTime CreatedAt, DateTime ExpiresAt, DateTime? RevokedAt, bool IsActive,
    bool Replaced, string? CreatedByIp, string? RevokedByIp);

public interface IRefreshTokenService
{
    Task<TokenPair> IssueAsync(ApplicationUser user, string? ipAddress, CancellationToken ct = default);
    Task<TokenPair?> RotateAsync(string refreshToken, string? ipAddress, CancellationToken ct = default);
    Task<bool> RevokeAsync(string refreshToken, string? ipAddress, string? ownerUserId = null, CancellationToken ct = default);
    Task RevokeAllAsync(string userId, string? ipAddress, CancellationToken ct = default);
    Task<IReadOnlyList<RefreshTokenInfo>> GetHistoryAsync(string userId, int take = 50, CancellationToken ct = default);
}
