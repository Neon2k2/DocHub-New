using DocHub.Core.Entities;

namespace DocHub.Core.Interfaces.Repositories;

public interface IRoleRepository : IRepository<Role>
{
    Task<Role?> GetByNameAsync(string name);
    Task<bool> ExistsAsync(string name);
    Task<IEnumerable<Role>> GetActiveRolesAsync();
    Task<IEnumerable<Role>> GetRolesByUserAsync(Guid userId);
}
