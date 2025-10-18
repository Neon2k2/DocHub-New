using DocHub.Core.Entities;

namespace DocHub.Core.Interfaces.Repositories;

public interface IUserRoleRepository : IRepository<UserRole>
{
    Task<IEnumerable<UserRole>> GetByUserIdAsync(Guid userId);
    Task<IEnumerable<UserRole>> GetByRoleIdAsync(Guid roleId);
    Task<bool> ExistsAsync(Guid userId, Guid roleId);
    Task RemoveUserRolesAsync(Guid userId);
    Task AddUserRoleAsync(Guid userId, Guid roleId);
    Task AssignRolesToUserAsync(Guid userId, IEnumerable<string> roleNames);
}
