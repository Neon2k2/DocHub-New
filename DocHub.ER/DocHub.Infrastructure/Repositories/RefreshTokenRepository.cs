using DocHub.Core.Entities;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DocHub.Infrastructure.Repositories;

public class RefreshTokenRepository : Repository<RefreshToken>, IRefreshTokenRepository
{
    public RefreshTokenRepository(DocHubDbContext context) : base(context)
    {
    }

    public async Task<RefreshToken?> GetByTokenAsync(string token)
    {
        return await _dbSet
            .FirstOrDefaultAsync(rt => rt.Token == token);
    }

    public async Task<IEnumerable<RefreshToken>> GetByUserIdAsync(Guid userId)
    {
        return await _dbSet
            .Where(rt => rt.UserId == userId)
            .ToListAsync();
    }

    public async Task<IEnumerable<RefreshToken>> GetExpiredTokensAsync()
    {
        return await _dbSet
            .Where(rt => rt.ExpiresAt <= DateTime.UtcNow)
            .ToListAsync();
    }

    public async Task<bool> ExistsByTokenAsync(string token)
    {
        return await _dbSet
            .AnyAsync(rt => rt.Token == token);
    }

    public async Task RevokeTokenAsync(string token)
    {
        var refreshToken = await GetByTokenAsync(token);
        if (refreshToken != null)
        {
            refreshToken.RevokedAt = DateTime.UtcNow;
            await UpdateAsync(refreshToken);
        }
    }

    public async Task RevokeAllUserTokensAsync(Guid userId)
    {
        var tokens = await GetByUserIdAsync(userId);
        foreach (var token in tokens)
        {
            token.RevokedAt = DateTime.UtcNow;
        }
        await UpdateRangeAsync(tokens);
    }
}
