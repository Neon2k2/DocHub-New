using DocHub.Core.Entities;

namespace DocHub.Core.Interfaces.Repositories;

public interface IUserRepository : IRepository<User>
{
    Task<User?> GetByUsernameAsync(string username);
    Task<User?> GetByEmailAsync(string email);
    Task<bool> IsUsernameAvailableAsync(string username);
    Task<bool> IsEmailAvailableAsync(string email);
    Task<IEnumerable<User>> GetActiveUsersAsync();
    Task<IEnumerable<User>> GetUsersByRoleAsync(Guid roleId);
    
    // Advanced query methods for UserManagementService
    Task<User?> GetByIdWithRolesAsync(Guid id);
    Task<IEnumerable<User>> GetUsersWithRolesAsync();
    Task<IEnumerable<User>> GetUsersWithFiltersAsync(string? searchTerm = null, string? role = null, string? department = null, bool? isActive = null);
    Task<IEnumerable<User>> GetRecentUsersAsync(int count = 10);
    Task<IEnumerable<User>> GetUsersByRoleNameAsync(string roleName);
    Task<IEnumerable<User>> GetUsersByDepartmentAsync(string department);
    Task<IEnumerable<User>> SearchUsersAsync(string searchTerm, int limit = 20);
    Task<IEnumerable<User>> GetInactiveUsersAsync(int daysSinceLastLogin = 30);
    Task<IEnumerable<User>> GetUsersCreatedInDateRangeAsync(DateTime startDate, DateTime endDate);
    Task<User?> GetByResetTokenAsync(string token);
    Task<Dictionary<string, int>> GetUserStatsAsync();
    Task<Dictionary<string, int>> GetUsersByRoleStatsAsync();
    Task<Dictionary<string, int>> GetUsersByDepartmentStatsAsync();
    
    // Bulk operations
    Task<IEnumerable<User>> GetUsersByIdsAsync(IEnumerable<Guid> userIds);
    Task BulkUpdateUserStatusAsync(IEnumerable<Guid> userIds, bool isActive);
    Task BulkDeleteUsersAsync(IEnumerable<Guid> userIds);
}