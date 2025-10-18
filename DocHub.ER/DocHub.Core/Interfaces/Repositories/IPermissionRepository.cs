using DocHub.Core.Entities;

namespace DocHub.Core.Interfaces.Repositories;

public interface IPermissionRepository : IRepository<Permission>
{
    Task<IEnumerable<Permission>> GetActiveAsync();
    Task<Permission?> GetByNameAsync(string name);
    Task<bool> ExistsByNameAsync(string name);
    Task<IEnumerable<Permission>> GetByCategoryAsync(string category);
}
