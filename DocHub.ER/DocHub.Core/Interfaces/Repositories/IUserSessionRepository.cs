using DocHub.Core.Entities;
using System.Linq.Expressions;

namespace DocHub.Core.Interfaces.Repositories;

public interface IUserSessionRepository : IRepository<UserSession>
{
    Task<IEnumerable<UserSession>> GetByUserIdAsync(Guid userId);
    Task<IEnumerable<UserSession>> GetActiveSessionsAsync();
    Task<IEnumerable<UserSession>> GetExpiredSessionsAsync();
    Task<UserSession?> GetBySessionIdAsync(string sessionId);
    Task<IEnumerable<UserSession>> GetSessionsByIpAddressAsync(string ipAddress);
    Task<int> GetActiveSessionCountAsync();
    Task<int> GetActiveSessionCountByUserIdAsync(Guid userId);
    new Task<IEnumerable<UserSession>> GetIncludingAsync(Expression<Func<UserSession, bool>>? predicate = null, params Expression<Func<UserSession, object>>[] includeProperties);
    new Task<UserSession?> GetFirstIncludingAsync(Expression<Func<UserSession, bool>> predicate, params Expression<Func<UserSession, object>>[] includeProperties);
    Task<int> GetSessionsCountByDateRangeAsync(DateTime startDate, DateTime endDate);
    Task<int> GetUniqueUsersCountByDateRangeAsync(DateTime startDate, DateTime endDate);
    Task<Dictionary<string, int>> GetSessionsByDeviceTypeAsync();
    Task<Dictionary<string, int>> GetSessionsByBrowserAsync();
    Task<Dictionary<string, int>> GetSessionsByOperatingSystemAsync();
    Task<Dictionary<string, int>> GetSessionsByDepartmentAsync();
    Task<Dictionary<string, int>> GetSessionsByHourAsync(DateTime date);
    Task<IEnumerable<(DateTime LastActivityAt, DateTime CreatedAt)>> GetActiveSessionsForStatsAsync();
}
