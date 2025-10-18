using DocHub.Core.Entities;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DocHub.Infrastructure.Repositories;

public class UserRepository : Repository<User>, IUserRepository
{
    public UserRepository(DocHubDbContext context) : base(context)
    {
    }

    public async Task<User?> GetByEmailAsync(string email)
    {
        return await _dbSet
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Email == email);
    }

    public async Task<User?> GetByUsernameAsync(string username)
    {
        return await _dbSet
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Username == username);
    }

    public async Task<IEnumerable<User>> GetUsersByRoleAsync(string roleName)
    {
        return await _dbSet
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .Where(u => u.UserRoles.Any(ur => ur.Role.Name == roleName))
            .ToListAsync();
    }

    public async Task<bool> EmailExistsAsync(string email)
    {
        return await _dbSet.AnyAsync(u => u.Email == email);
    }

    public async Task<bool> UsernameExistsAsync(string username)
    {
        return await _dbSet.AnyAsync(u => u.Username == username);
    }

    public async Task<IEnumerable<User>> GetActiveUsersAsync()
    {
        return await _dbSet
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .Where(u => u.IsActive)
            .ToListAsync();
    }

    public async Task<IEnumerable<User>> GetUsersByModuleAsync(Guid moduleId)
    {
        // This would need to be implemented based on your business logic
        // For now, returning all active users
        return await GetActiveUsersAsync();
    }

    public async Task<bool> IsUsernameAvailableAsync(string username)
    {
        return !await _dbSet.AnyAsync(u => u.Username == username);
    }

    public async Task<bool> IsEmailAvailableAsync(string email)
    {
        return !await _dbSet.AnyAsync(u => u.Email == email);
    }

    public async Task<IEnumerable<User>> GetUsersByRoleAsync(Guid roleId)
    {
        return await _dbSet
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .Where(u => u.UserRoles.Any(ur => ur.RoleId == roleId))
            .ToListAsync();
    }

    public async Task<User?> GetByIdWithRolesAsync(Guid id)
    {
        return await _dbSet
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Id == id);
    }

    public async Task<IEnumerable<User>> GetUsersWithRolesAsync()
    {
        return await _dbSet
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .ToListAsync();
    }

    public async Task<IEnumerable<User>> GetUsersWithFiltersAsync(string? searchTerm = null, string? role = null, string? department = null, bool? isActive = null)
    {
        var query = _dbSet
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .AsQueryable();

        if (!string.IsNullOrEmpty(searchTerm))
        {
            var searchLower = searchTerm.ToLower();
            query = query.Where(u => 
                u.Username.ToLower().Contains(searchLower) ||
                u.Email.ToLower().Contains(searchLower) ||
                u.FirstName.ToLower().Contains(searchLower) ||
                u.LastName.ToLower().Contains(searchLower) ||
                (u.Department != null && u.Department.ToLower().Contains(searchLower)) ||
                (u.EmployeeId != null && u.EmployeeId.ToLower().Contains(searchLower))
            );
        }

        if (!string.IsNullOrEmpty(role))
        {
            query = query.Where(u => u.UserRoles.Any(ur => ur.Role.Name == role));
        }

        if (!string.IsNullOrEmpty(department))
        {
            query = query.Where(u => u.Department == department);
        }

        if (isActive.HasValue)
        {
            query = query.Where(u => u.IsActive == isActive.Value);
        }

        return await query.ToListAsync();
    }

    public async Task<IEnumerable<User>> GetRecentUsersAsync(int count = 10)
    {
        return await _dbSet
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .OrderByDescending(u => u.CreatedAt)
            .Take(count)
            .ToListAsync();
    }

    public async Task<IEnumerable<User>> GetUsersByRoleNameAsync(string roleName)
    {
        return await _dbSet
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .Where(u => u.UserRoles.Any(ur => ur.Role.Name == roleName))
            .ToListAsync();
    }

    public async Task<IEnumerable<User>> GetUsersByDepartmentAsync(string department)
    {
        return await _dbSet
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .Where(u => u.Department == department)
            .ToListAsync();
    }

    public async Task<IEnumerable<User>> SearchUsersAsync(string searchTerm, int limit = 20)
    {
        var searchLower = searchTerm.ToLower();
        return await _dbSet
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .Where(u => 
                u.Username.ToLower().Contains(searchLower) ||
                u.Email.ToLower().Contains(searchLower) ||
                u.FirstName.ToLower().Contains(searchLower) ||
                u.LastName.ToLower().Contains(searchLower) ||
                (u.Department != null && u.Department.ToLower().Contains(searchLower)) ||
                (u.EmployeeId != null && u.EmployeeId.ToLower().Contains(searchLower))
            )
            .Take(limit)
            .ToListAsync();
    }

    public async Task<IEnumerable<User>> GetInactiveUsersAsync(int daysSinceLastLogin = 30)
    {
        var cutoffDate = DateTime.UtcNow.AddDays(-daysSinceLastLogin);
        return await _dbSet
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .Where(u => u.LastLoginAt == null || u.LastLoginAt < cutoffDate)
            .ToListAsync();
    }

    public async Task<IEnumerable<User>> GetUsersCreatedInDateRangeAsync(DateTime startDate, DateTime endDate)
    {
        return await _dbSet
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .Where(u => u.CreatedAt >= startDate && u.CreatedAt <= endDate)
            .ToListAsync();
    }

    public async Task<User?> GetByResetTokenAsync(string token)
    {
        return await _dbSet
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Notes != null && u.Notes.Contains($"RESET_TOKEN:{token}:"));
    }

    public async Task<Dictionary<string, int>> GetUserStatsAsync()
    {
        var totalUsers = await _dbSet.CountAsync();
        var activeUsers = await _dbSet.CountAsync(u => u.IsActive);
        var inactiveUsers = totalUsers - activeUsers;
        var newUsersThisMonth = await _dbSet.CountAsync(u => u.CreatedAt >= DateTime.UtcNow.AddDays(-30));
        var recentLogins = await _dbSet.CountAsync(u => u.LastLoginAt >= DateTime.UtcNow.AddHours(-24));

        return new Dictionary<string, int>
        {
            { "TotalUsers", totalUsers },
            { "ActiveUsers", activeUsers },
            { "InactiveUsers", inactiveUsers },
            { "NewUsersThisMonth", newUsersThisMonth },
            { "RecentLogins", recentLogins }
        };
    }

    public async Task<Dictionary<string, int>> GetUsersByRoleStatsAsync()
    {
        var usersByRole = await _context.UserRoles
            .Include(ur => ur.Role)
            .GroupBy(ur => ur.Role.Name)
            .ToDictionaryAsync(g => g.Key, g => g.Count());

        return usersByRole;
    }

    public async Task<Dictionary<string, int>> GetUsersByDepartmentStatsAsync()
    {
        var usersByDepartment = await _dbSet
            .Where(u => !string.IsNullOrEmpty(u.Department))
            .GroupBy(u => u.Department!)
            .ToDictionaryAsync(g => g.Key, g => g.Count());

        return usersByDepartment;
    }

    public async Task<IEnumerable<User>> GetUsersByIdsAsync(IEnumerable<Guid> userIds)
    {
        return await _dbSet
            .Include(u => u.UserRoles)
            .ThenInclude(ur => ur.Role)
            .Where(u => userIds.Contains(u.Id))
            .ToListAsync();
    }

    public async Task BulkUpdateUserStatusAsync(IEnumerable<Guid> userIds, bool isActive)
    {
        var users = await _dbSet
            .Where(u => userIds.Contains(u.Id))
            .ToListAsync();

        foreach (var user in users)
        {
            user.IsActive = isActive;
            user.UpdatedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync();
    }

    public async Task BulkDeleteUsersAsync(IEnumerable<Guid> userIds)
    {
        var users = await _dbSet
            .Where(u => userIds.Contains(u.Id))
            .ToListAsync();

        foreach (var user in users)
        {
            user.IsActive = false;
            user.DeletedAt = DateTime.UtcNow;
            user.UpdatedAt = DateTime.UtcNow;
        }

        await _context.SaveChangesAsync();
    }
}
