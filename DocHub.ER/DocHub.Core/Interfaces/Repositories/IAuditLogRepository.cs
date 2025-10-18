using DocHub.Core.Entities;

namespace DocHub.Core.Interfaces.Repositories;

public interface IAuditLogRepository : IRepository<AuditLog>
{
    Task<IEnumerable<AuditLog>> GetByUserIdAsync(Guid userId, int page = 1, int pageSize = 20);
    Task<IEnumerable<AuditLog>> GetByActionAsync(string action);
    Task<IEnumerable<AuditLog>> GetRecentAsync(int count = 100);
    Task<int> GetCountByUserIdAsync(Guid userId);
}
