using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Platform.IdentityServer.Data;
using Platform.IdentityServer.Models;
using Platform.IdentityServer.Options;

namespace Platform.IdentityServer.Services;

public sealed class RefreshTokenService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> users,
    IJwtTokenService jwt,
    IOptions<JwtSettings> options,
    TimeProvider time,
    ILogger<RefreshTokenService> logger) : IRefreshTokenService
{
    private readonly JwtSettings _settings = options.Value;

    public async Task<TokenPair> IssueAsync(ApplicationUser user, string? ipAddress, CancellationToken ct = default)
    {
        var roles = (await users.GetRolesAsync(user)).ToList();
        var (raw, entity) = CreateRefreshToken(user.Id, ipAddress);

        db.RefreshTokens.Add(entity);
        await db.SaveChangesAsync(ct);

        return new TokenPair(jwt.GenerateAccessToken(user, roles), raw, entity.ExpiresAt, user, roles);
    }

    public async Task<TokenPair?> RotateAsync(string refreshToken, string? ipAddress, CancellationToken ct = default)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var hash = JwtTokenService.Hash(refreshToken);

        var stored = await db.RefreshTokens.AsNoTracking().FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (stored is null) return null;

        if (stored.RevokedAt is not null)
        {
            // Відкликаний токен пред'явлено знову: його або вкрали, або клієнт повторив запит. Обережно вважаємо
            // це компрометацією і відкликаємо всі активні токени користувача, змусивши його увійти заново.
            logger.LogWarning("Revoked refresh token reuse detected for user {UserId} from {Ip}; revoking all active tokens",
                stored.UserId, ipAddress);
            await RevokeAllActiveAsync(stored.UserId, ipAddress, now, ct);
            return null;
        }

        if (stored.ExpiresAt <= now) return null;

        var user = await users.FindByIdAsync(stored.UserId);
        if (user is null || await users.IsLockedOutAsync(user))
        {
            await RevokeAllActiveAsync(stored.UserId, ipAddress, now, ct);
            return null;
        }

        var (raw, replacement) = CreateRefreshToken(user.Id, ipAddress);

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Атомарне відкликання: UPDATE ... WHERE RevokedAt IS NULL. Якщо два запити оновлюють той самий токен
        // одночасно, лише один отримає 1 змінений рядок, другий отримає 0 і буде відхилений.
        var revoked = await db.RefreshTokens
            .Where(t => t.Id == stored.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.RevokedAt, now)
                .SetProperty(t => t.RevokedByIp, ipAddress)
                .SetProperty(t => t.ReplacedByTokenHash, replacement.TokenHash), ct);

        if (revoked == 0) return null;

        db.RefreshTokens.Add(replacement);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var roles = (await users.GetRolesAsync(user)).ToList();
        return new TokenPair(jwt.GenerateAccessToken(user, roles), raw, replacement.ExpiresAt, user, roles);
    }

    public async Task<bool> RevokeAsync(
        string refreshToken, string? ipAddress, string? ownerUserId = null, CancellationToken ct = default)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var hash = JwtTokenService.Hash(refreshToken);

        var revoked = await db.RefreshTokens
            .Where(t => t.TokenHash == hash && t.RevokedAt == null && (ownerUserId == null || t.UserId == ownerUserId))
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.RevokedAt, now)
                .SetProperty(t => t.RevokedByIp, ipAddress), ct);

        return revoked > 0;
    }

    public Task RevokeAllAsync(string userId, string? ipAddress, CancellationToken ct = default) =>
        RevokeAllActiveAsync(userId, ipAddress, time.GetUtcNow().UtcDateTime, ct);

    public async Task<IReadOnlyList<RefreshTokenInfo>> GetHistoryAsync(string userId, int take = 50, CancellationToken ct = default)
    {
        var now = time.GetUtcNow().UtcDateTime;

        return await db.RefreshTokens
            .AsNoTracking()
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.CreatedAt)
            .Take(take)
            .Select(t => new RefreshTokenInfo(
                t.Id, t.CreatedAt, t.ExpiresAt, t.RevokedAt,
                t.RevokedAt == null && t.ExpiresAt > now,
                t.ReplacedByTokenHash != null,
                t.CreatedByIp, t.RevokedByIp))
            .ToListAsync(ct);
    }

    private Task<int> RevokeAllActiveAsync(string userId, string? ipAddress, DateTime now, CancellationToken ct) =>
        db.RefreshTokens
            .Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s
                .SetProperty(t => t.RevokedAt, now)
                .SetProperty(t => t.RevokedByIp, ipAddress), ct);

    private (string Raw, RefreshToken Entity) CreateRefreshToken(string userId, string? ipAddress)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var raw = jwt.GenerateRefreshToken();

        return (raw, new RefreshToken
        {
            UserId = userId,
            TokenHash = JwtTokenService.Hash(raw),
            CreatedAt = now,
            ExpiresAt = now.AddDays(_settings.RefreshTokenDays),
            CreatedByIp = ipAddress
        });
    }
}
