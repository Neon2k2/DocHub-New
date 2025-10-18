using DocHub.Core.Entities;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace DocHub.Infrastructure.Repositories;

public class UserSessionRepository : Repository<UserSession>, IUserSessionRepository
{
    public UserSessionRepository(DocHubDbContext context) : base(context)
    {
    }

    public async Task<IEnumerable<UserSession>> GetByUserIdAsync(Guid userId)
    {
        return await _dbSet
            .Where(us => us.UserId == userId)
            .ToListAsync();
    }

    public async Task<IEnumerable<UserSession>> GetActiveSessionsAsync()
    {
        return await _dbSet
            .Where(us => us.IsActive && us.ExpiresAt > DateTime.UtcNow)
            .ToListAsync();
    }

    public async Task<IEnumerable<UserSession>> GetExpiredSessionsAsync()
    {
        return await _dbSet
            .Where(us => !us.IsActive || us.ExpiresAt <= DateTime.UtcNow)
            .ToListAsync();
    }

    public async Task<UserSession?> GetBySessionIdAsync(string sessionId)
    {
        return await _dbSet
            .FirstOrDefaultAsync(us => us.SessionToken == sessionId);
    }

    public async Task<IEnumerable<UserSession>> GetSessionsByIpAddressAsync(string ipAddress)
    {
        return await _dbSet
            .Where(us => us.IpAddress == ipAddress)
            .ToListAsync();
    }

    public async Task<int> GetActiveSessionCountAsync()
    {
        return await _dbSet
            .CountAsync(us => us.IsActive && us.ExpiresAt > DateTime.UtcNow);
    }

    public async Task<int> GetActiveSessionCountByUserIdAsync(Guid userId)
    {
        return await _dbSet
            .CountAsync(us => us.UserId == userId && us.IsActive && us.ExpiresAt > DateTime.UtcNow);
    }

    public new async Task<IEnumerable<UserSession>> GetIncludingAsync(Expression<Func<UserSession, bool>>? predicate = null, params Expression<Func<UserSession, object>>[] includeProperties)
    {
        var query = _dbSet.AsQueryable();

        foreach (var includeProperty in includeProperties)
        {
            query = query.Include(includeProperty);
        }

        if (predicate != null)
        {
            query = query.Where(predicate);
        }

        return await query.ToListAsync();
    }

    public new async Task<UserSession?> GetFirstIncludingAsync(Expression<Func<UserSession, bool>> predicate, params Expression<Func<UserSession, object>>[] includeProperties)
    {
        var query = _dbSet.AsQueryable();

        foreach (var includeProperty in includeProperties)
        {
            query = query.Include(includeProperty);
        }

        return await query.FirstOrDefaultAsync(predicate);
    }

    public async Task<int> GetSessionsCountByDateRangeAsync(DateTime startDate, DateTime endDate)
    {
        return await _dbSet
            .Where(s => s.CreatedAt >= startDate && s.CreatedAt <= endDate)
            .CountAsync();
    }

    public async Task<int> GetUniqueUsersCountByDateRangeAsync(DateTime startDate, DateTime endDate)
    {
        return await _dbSet
            .Where(s => s.CreatedAt >= startDate && s.CreatedAt <= endDate)
            .Select(s => s.UserId)
            .Distinct()
            .CountAsync();
    }

    public async Task<Dictionary<string, int>> GetSessionsByDeviceTypeAsync()
    {
        var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);
        return await _dbSet
            .Where(s => s.CreatedAt >= thirtyDaysAgo)
            .GroupBy(s => s.DeviceType ?? "Unknown")
            .ToDictionaryAsync(g => g.Key, g => g.Count());
    }

    public async Task<Dictionary<string, int>> GetSessionsByBrowserAsync()
    {
        var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);
        return await _dbSet
            .Where(s => s.CreatedAt >= thirtyDaysAgo)
            .GroupBy(s => s.BrowserName ?? "Unknown")
            .ToDictionaryAsync(g => g.Key, g => g.Count());
    }

    public async Task<Dictionary<string, int>> GetSessionsByOperatingSystemAsync()
    {
        var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);
        return await _dbSet
            .Where(s => s.CreatedAt >= thirtyDaysAgo)
            .GroupBy(s => s.OperatingSystem ?? "Unknown")
            .ToDictionaryAsync(g => g.Key, g => g.Count());
    }

    public async Task<Dictionary<string, int>> GetSessionsByDepartmentAsync()
    {
        var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);
        return await _dbSet
            .Where(s => s.CreatedAt >= thirtyDaysAgo)
            .Join(_context.Set<User>(),
                s => s.UserId,
                u => u.Id,
                (s, u) => new { Department = u.Department ?? "Unknown" })
            .GroupBy(x => x.Department)
            .ToDictionaryAsync(g => g.Key, g => g.Count());
    }

    public async Task<Dictionary<string, int>> GetSessionsByHourAsync(DateTime date)
    {
        var startOfDay = date.Date;
        var endOfDay = startOfDay.AddDays(1);

        return await _dbSet
            .Where(s => s.CreatedAt >= startOfDay && s.CreatedAt < endOfDay)
            .GroupBy(s => s.CreatedAt.Hour)
            .ToDictionaryAsync(g => g.Key.ToString(), g => g.Count());
    }

    public async Task<IEnumerable<(DateTime LastActivityAt, DateTime CreatedAt)>> GetActiveSessionsForStatsAsync()
    {
        var thirtyDaysAgo = DateTime.UtcNow.AddDays(-30);
        return await _dbSet
            .Where(s => s.CreatedAt >= thirtyDaysAgo)
            .Select(s => new { s.LastActivityAt, s.CreatedAt })
            .Select(s => new ValueTuple<DateTime, DateTime>(s.LastActivityAt, s.CreatedAt))
            .ToListAsync();
    }
}
