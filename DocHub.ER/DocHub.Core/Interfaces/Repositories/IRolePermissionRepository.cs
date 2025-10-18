using DocHub.Core.Entities;

namespace DocHub.Core.Interfaces.Repositories;

public interface IRolePermissionRepository : IRepository<RolePermission>
{
    Task<IEnumerable<RolePermission>> GetByRoleIdAsync(Guid roleId);
    Task<IEnumerable<RolePermission>> GetByPermissionIdAsync(Guid permissionId);
    Task<bool> ExistsAsync(Guid roleId, Guid permissionId);
    Task<IEnumerable<Permission>> GetPermissionsByRoleIdAsync(Guid roleId);
    Task<IEnumerable<Role>> GetRolesByPermissionIdAsync(Guid permissionId);
}
