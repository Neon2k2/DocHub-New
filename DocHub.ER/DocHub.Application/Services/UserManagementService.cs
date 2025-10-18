using DocHub.Core.Entities;
using DocHub.Core.Interfaces;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Shared.DTOs.Common;
using DocHub.Shared.DTOs.Users;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography;
using System.Text;

namespace DocHub.Application.Services;

public class UserManagementService : IUserManagementService
{
    private readonly IUserRepository _userRepository;
    private readonly IRoleRepository _roleRepository;
    private readonly IUserRoleRepository _userRoleRepository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly IPasswordPolicyService _passwordPolicyService;
    private readonly ILogger<UserManagementService> _logger;
    private readonly ICacheService _cacheService;

    public UserManagementService(IUserRepository userRepository, IRoleRepository roleRepository, IUserRoleRepository userRoleRepository, IAuditLogRepository auditLogRepository, IPasswordPolicyService passwordPolicyService, ILogger<UserManagementService> logger, ICacheService cacheService)
    {
        _userRepository = userRepository;
        _roleRepository = roleRepository;
        _userRoleRepository = userRoleRepository;
        _auditLogRepository = auditLogRepository;
        _passwordPolicyService = passwordPolicyService;
        _logger = logger;
        _cacheService = cacheService;
    }

    public async Task<PaginatedResponse<UserDto>> GetUsersAsync(GetUsersRequest request)
    {
        try
        {
            // Create cache key based on request parameters
            var cacheKey = $"users:{request.Page}:{request.PageSize}:{request.SearchTerm}:{request.Role}:{request.Department}:{request.IsActive}:{request.SortBy}:{request.SortDirection}";
            
            return await _cacheService.GetOrSetAsync(cacheKey, async () =>
            {
                var users = await _userRepository.GetUsersWithFiltersAsync(
                    request.SearchTerm, 
                    request.Role, 
                    request.Department, 
                    request.IsActive);

                // Apply sorting in memory (for complex sorting, consider moving to repository)
                var sortedUsers = request.SortBy?.ToLower() switch
                {
                    "username" => request.SortDirection == "asc" ? users.OrderBy(u => u.Username) : users.OrderByDescending(u => u.Username),
                    "email" => request.SortDirection == "asc" ? users.OrderBy(u => u.Email) : users.OrderByDescending(u => u.Email),
                    "firstname" => request.SortDirection == "asc" ? users.OrderBy(u => u.FirstName) : users.OrderByDescending(u => u.FirstName),
                    "lastname" => request.SortDirection == "asc" ? users.OrderBy(u => u.LastName) : users.OrderByDescending(u => u.LastName),
                    "department" => request.SortDirection == "asc" ? users.OrderBy(u => u.Department) : users.OrderByDescending(u => u.Department),
                    "lastlogin" => request.SortDirection == "asc" ? users.OrderBy(u => u.LastLoginAt) : users.OrderByDescending(u => u.LastLoginAt),
                    _ => request.SortDirection == "asc" ? users.OrderBy(u => u.CreatedAt) : users.OrderByDescending(u => u.CreatedAt)
                };

                var totalCount = sortedUsers.Count();
                var pagedUsers = sortedUsers
                    .Skip((request.Page - 1) * request.PageSize)
                    .Take(request.PageSize)
                    .ToList();

                var userDtos = pagedUsers.Select(u => MapToUserDto(u)).ToList();

                return new PaginatedResponse<UserDto>
                {
                    Items = userDtos,
                    TotalCount = totalCount,
                    Page = request.Page,
                    PageSize = request.PageSize,
                    TotalPages = (int)Math.Ceiling((double)totalCount / request.PageSize)
                };
            }, TimeSpan.FromMinutes(5)); // Cache for 5 minutes
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting users");
            throw;
        }
    }

    public async Task<UserDto?> GetUserByIdAsync(Guid userId)
    {
        try
        {
            var user = await _userRepository.GetByIdWithRolesAsync(userId);

            return user != null ? MapToUserDto(user) : null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user by ID: {UserId}", userId);
            throw;
        }
    }

    public async Task<UserDto> CreateUserAsync(CreateUserRequest request, string currentUserId)
    {
        try
        {
            // Check if username already exists
            if (await _userRepository.GetByUsernameAsync(request.Username) != null)
            {
                throw new ArgumentException("Username already exists");
            }

            // Check if email already exists
            if (await _userRepository.GetByEmailAsync(request.Email) != null)
            {
                throw new ArgumentException("Email already exists");
            }

            // Validate password against policy
            var passwordValidation = _passwordPolicyService.ValidatePassword(request.Password, request.Username, request.Email);
            if (!passwordValidation.IsValid)
            {
                throw new ArgumentException($"Password does not meet requirements: {string.Join(", ", passwordValidation.Errors)}");
            }

            var user = new User
            {
                Username = request.Username,
                Email = request.Email,
                FirstName = request.FirstName,
                LastName = request.LastName,
                PhoneNumber = request.PhoneNumber,
                Department = request.Department ?? string.Empty,
                EmployeeId = request.EmployeeId,
                JobTitle = request.JobTitle,
                Address = request.Address,
                City = request.City,
                State = request.State,
                ZipCode = request.ZipCode,
                Country = request.Country,
                IsActive = request.IsActive,
                Notes = request.Notes,
                PasswordHash = HashPassword(request.Password),
                PasswordChangedAt = DateTime.UtcNow,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            await _userRepository.AddAsync(user);

            // Assign roles
            _logger.LogInformation("🔍 [CREATE-USER] Role assignment - Request.Roles: {Roles}", string.Join(", ", request.Roles));
            if (request.Roles.Any())
            {
                await AssignRolesToUserAsync(user.Id, request.Roles);
                _logger.LogInformation("✅ [CREATE-USER] Roles assigned successfully to user: {UserId}", user.Id);
            }
            else
            {
                _logger.LogWarning("⚠️ [CREATE-USER] No roles provided for user: {UserId}", user.Id);
            }

            // Invalidate user-related caches
            _cacheService.RemovePattern("users:*");
            _cacheService.RemovePattern("stats:*");

            // Log activity
            await LogUserActivityAsync(user.Id, "USER_CREATED", $"User created by {currentUserId}", "", "");

            return MapToUserDto(user);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating user");
            throw;
        }
    }

    public async Task<UserDto> UpdateUserAsync(Guid userId, UpdateUserRequest request, string currentUserId)
    {
        try
        {
            var user = await _userRepository.GetByIdWithRolesAsync(userId);

            if (user == null)
            {
                throw new ArgumentException("User not found");
            }

            // Update fields if provided
            if (!string.IsNullOrEmpty(request.Username))
            {
                // Check if username is already taken by another user
                var existingUser = await _userRepository.GetByUsernameAsync(request.Username);
                if (existingUser != null && existingUser.Id != userId)
                {
                    throw new ArgumentException("Username already exists");
                }
                user.Username = request.Username;
            }

            if (!string.IsNullOrEmpty(request.FirstName))
                user.FirstName = request.FirstName;

            if (!string.IsNullOrEmpty(request.LastName))
                user.LastName = request.LastName;

            if (!string.IsNullOrEmpty(request.Email))
            {
                // Check if email is already taken by another user
                var existingUser = await _userRepository.GetByEmailAsync(request.Email);
                if (existingUser != null && existingUser.Id != userId)
                {
                    throw new ArgumentException("Email already exists");
                }
                user.Email = request.Email;
            }

            if (request.PhoneNumber != null)
                user.PhoneNumber = request.PhoneNumber;

            if (request.Department != null)
                user.Department = request.Department;

            if (request.EmployeeId != null)
                user.EmployeeId = request.EmployeeId;

            if (request.JobTitle != null)
                user.JobTitle = request.JobTitle;

            if (request.Address != null)
                user.Address = request.Address;

            if (request.City != null)
                user.City = request.City;

            if (request.State != null)
                user.State = request.State;

            if (request.ZipCode != null)
                user.ZipCode = request.ZipCode;

            if (request.Country != null)
                user.Country = request.Country;

            if (request.IsActive.HasValue)
                user.IsActive = request.IsActive.Value;

            if (request.Notes != null)
                user.Notes = request.Notes;

            user.UpdatedAt = DateTime.UtcNow;

            await _userRepository.UpdateAsync(user);

            // Update roles if provided
            if (request.Roles != null)
            {
                _logger.LogInformation("🔍 [UPDATE-USER] Role update - Request.Roles: {Roles}", string.Join(", ", request.Roles));
                await UpdateUserRolesAsync(userId, request.Roles);
                _logger.LogInformation("✅ [UPDATE-USER] Roles updated successfully for user: {UserId}", userId);
            }

            // Log activity
            await LogUserActivityAsync(userId, "USER_UPDATED", $"User updated by {currentUserId}", "", "");

            return MapToUserDto(user);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating user: {UserId}", userId);
            throw;
        }
    }

    public async Task<bool> DeleteUserAsync(Guid userId, string currentUserId)
    {
        try
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                return false;
            }

            // Soft delete - just deactivate
            user.IsActive = false;
            user.UpdatedAt = DateTime.UtcNow;

            await _userRepository.UpdateAsync(user);

            // Log activity
            await LogUserActivityAsync(userId, "USER_DELETED", $"User deleted by {currentUserId}", "", "");

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting user: {UserId}", userId);
            throw;
        }
    }

    public async Task<bool> ToggleUserStatusAsync(Guid userId, bool isActive, string currentUserId)
    {
        try
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                return false;
            }

            user.IsActive = isActive;
            user.UpdatedAt = DateTime.UtcNow;

            await _userRepository.UpdateAsync(user);

            // Log activity
            var action = isActive ? "USER_ACTIVATED" : "USER_DEACTIVATED";
            await LogUserActivityAsync(userId, action, $"User {(isActive ? "activated" : "deactivated")} by {currentUserId}", "", "");

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error toggling user status: {UserId}", userId);
            throw;
        }
    }

    public async Task<bool> ChangePasswordAsync(Guid userId, ChangePasswordRequest request, string currentUserId)
    {
        try
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                return false;
            }

            // Verify current password
            if (!VerifyPassword(request.CurrentPassword, user.PasswordHash))
            {
                throw new UnauthorizedAccessException("Current password is incorrect");
            }

            // Validate new password
            if (request.NewPassword != request.ConfirmPassword)
            {
                throw new ArgumentException("New password and confirm password do not match");
            }

            // Validate password against policy
            var passwordValidation = _passwordPolicyService.ValidatePassword(request.NewPassword, user.Username, user.Email);
            if (!passwordValidation.IsValid)
            {
                throw new ArgumentException($"Password does not meet requirements: {string.Join(", ", passwordValidation.Errors)}");
            }

            user.PasswordHash = HashPassword(request.NewPassword);
            user.PasswordChangedAt = DateTime.UtcNow;
            user.UpdatedAt = DateTime.UtcNow;

            await _userRepository.UpdateAsync(user);

            // Log activity
            await LogUserActivityAsync(userId, "PASSWORD_CHANGED", "Password changed", "", "");

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error changing password for user: {UserId}", userId);
            throw;
        }
    }

    public async Task<bool> ResetPasswordAsync(ResetPasswordRequest request)
    {
        try
        {
            var user = await _userRepository.GetByEmailAsync(request.Email);
            if (user == null)
            {
                // Don't reveal if email exists or not
                return true;
            }

            // Generate reset token (simplified - in production, use proper token generation)
            var resetToken = GenerateSecureToken();
            
            // Store reset token in user notes temporarily (in production, use a proper reset token table)
            user.Notes = $"RESET_TOKEN:{resetToken}:{DateTime.UtcNow.AddHours(1):O}";
            user.UpdatedAt = DateTime.UtcNow;

            await _userRepository.UpdateAsync(user);

            // TODO: Send email with reset token
            _logger.LogInformation("Password reset token generated for user: {Email}", request.Email);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting password for email: {Email}", request.Email);
            throw;
        }
    }

    public async Task<bool> ConfirmPasswordResetAsync(ResetPasswordConfirmRequest request)
    {
        try
        {
            // Find user with reset token
            var user = await _userRepository.GetByResetTokenAsync(request.Token);

            if (user == null)
            {
                throw new ArgumentException("Invalid or expired reset token");
            }

            // Extract token and expiry from notes
            var tokenParts = user.Notes?.Split(':');
            if (tokenParts == null || tokenParts.Length < 3 || !DateTime.TryParse(tokenParts[2], out var expiry) || DateTime.UtcNow > expiry)
            {
                throw new ArgumentException("Invalid or expired reset token");
            }

            if (request.NewPassword != request.ConfirmPassword)
            {
                throw new ArgumentException("New password and confirm password do not match");
            }

            // Validate password against policy
            var passwordValidation = _passwordPolicyService.ValidatePassword(request.NewPassword, user.Username, user.Email);
            if (!passwordValidation.IsValid)
            {
                throw new ArgumentException($"Password does not meet requirements: {string.Join(", ", passwordValidation.Errors)}");
            }

            user.PasswordHash = HashPassword(request.NewPassword);
            user.PasswordChangedAt = DateTime.UtcNow;
            user.Notes = user.Notes?.Replace($"RESET_TOKEN:{request.Token}:{tokenParts[2]}", "") ?? string.Empty;
            user.UpdatedAt = DateTime.UtcNow;

            await _userRepository.UpdateAsync(user);

            // Log activity
            await LogUserActivityAsync(user.Id, "PASSWORD_RESET", "Password reset via token", "", "");

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error confirming password reset");
            throw;
        }
    }

    public async Task<bool> ForcePasswordChangeAsync(Guid userId, string newPassword, string currentUserId)
    {
        try
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                return false;
            }

            user.PasswordHash = HashPassword(newPassword);
            user.PasswordChangedAt = DateTime.UtcNow;
            user.UpdatedAt = DateTime.UtcNow;

            await _userRepository.UpdateAsync(user);

            // Log activity
            await LogUserActivityAsync(userId, "PASSWORD_FORCE_CHANGED", $"Password force changed by {currentUserId}", "", "");

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error force changing password for user: {UserId}", userId);
            throw;
        }
    }

    public async Task<UserStatsDto> GetUserStatsAsync()
    {
        try
        {
            var now = DateTime.UtcNow;
            var startOfMonth = new DateTime(now.Year, now.Month, 1);
            var last24Hours = now.AddHours(-24);

            var userStats = await _userRepository.GetUserStatsAsync();
            var usersByRole = await _userRepository.GetUsersByRoleStatsAsync();
            var usersByDepartment = await _userRepository.GetUsersByDepartmentStatsAsync();

            var totalUsers = userStats["TotalUsers"];
            var activeUsers = userStats["ActiveUsers"];
            var inactiveUsers = userStats["InactiveUsers"];
            var newUsersThisMonth = userStats["NewUsersThisMonth"];
            var recentLogins = userStats["RecentLogins"];

            return new UserStatsDto
            {
                TotalUsers = totalUsers,
                ActiveUsers = activeUsers,
                InactiveUsers = inactiveUsers,
                NewUsersThisMonth = newUsersThisMonth,
                UsersByRole = usersByRole,
                UsersByDepartment = usersByDepartment,
                RecentLogins = recentLogins
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user stats");
            throw;
        }
    }

    public async Task<List<UserDto>> GetRecentUsersAsync(int count = 10)
    {
        try
        {
            var users = await _userRepository.GetRecentUsersAsync(count);

            var userDtos = users.Select(u => MapToUserDto(u)).ToList();
            return userDtos;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting recent users");
            throw;
        }
    }

    public async Task<List<UserDto>> GetUsersByRoleAsync(string role)
    {
        try
        {
            var users = await _userRepository.GetUsersByRoleNameAsync(role);

            var userDtos = users.Select(u => MapToUserDto(u)).ToList();
            return userDtos;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting users by role: {Role}", role);
            throw;
        }
    }

    public async Task<List<UserDto>> GetUsersByDepartmentAsync(string department)
    {
        try
        {
            var users = await _userRepository.GetUsersByDepartmentAsync(department);

            var userDtos = users.Select(u => MapToUserDto(u)).ToList();
            return userDtos;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting users by department: {Department}", department);
            throw;
        }
    }

    public async Task<List<UserDto>> SearchUsersAsync(string searchTerm, int limit = 20)
    {
        try
        {
            var users = await _userRepository.SearchUsersAsync(searchTerm, limit);

            var userDtos = users.Select(u => MapToUserDto(u)).ToList();

            return userDtos;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error searching users: {SearchTerm}", searchTerm);
            throw;
        }
    }

    public async Task<List<UserDto>> GetInactiveUsersAsync(int daysSinceLastLogin = 30)
    {
        try
        {
            var users = await _userRepository.GetInactiveUsersAsync(daysSinceLastLogin);

            var userDtos = users.Select(u => MapToUserDto(u)).ToList();

            return userDtos;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting inactive users");
            throw;
        }
    }

    public async Task<List<UserDto>> GetUsersCreatedInDateRangeAsync(DateTime startDate, DateTime endDate)
    {
        try
        {
            var users = await _userRepository.GetUsersCreatedInDateRangeAsync(startDate, endDate);

            var userDtos = users.Select(u => MapToUserDto(u)).ToList();
            return userDtos;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting users created in date range");
            throw;
        }
    }

    public async Task<bool> LockUserAccountAsync(Guid userId, DateTime? lockUntil, string reason, string currentUserId)
    {
        try
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                return false;
            }

            user.AccountLockedUntil = lockUntil;
            user.UpdatedAt = DateTime.UtcNow;

            await _userRepository.UpdateAsync(user);

            // Log activity
            await LogUserActivityAsync(userId, "ACCOUNT_LOCKED", $"Account locked by {currentUserId}. Reason: {reason}", "", "");

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error locking user account: {UserId}", userId);
            throw;
        }
    }

    public async Task<bool> UnlockUserAccountAsync(Guid userId, string currentUserId)
    {
        try
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                return false;
            }

            user.AccountLockedUntil = null;
            user.FailedLoginAttempts = 0;
            user.UpdatedAt = DateTime.UtcNow;

            await _userRepository.UpdateAsync(user);

            // Log activity
            await LogUserActivityAsync(userId, "ACCOUNT_UNLOCKED", $"Account unlocked by {currentUserId}", "", "");

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error unlocking user account: {UserId}", userId);
            throw;
        }
    }

    public async Task<bool> ResetFailedLoginAttemptsAsync(Guid userId)
    {
        try
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                return false;
            }

            user.FailedLoginAttempts = 0;
            user.UpdatedAt = DateTime.UtcNow;

            await _userRepository.UpdateAsync(user);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error resetting failed login attempts for user: {UserId}", userId);
            throw;
        }
    }

    public async Task<bool> IsAccountLockedAsync(Guid userId)
    {
        try
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                return false;
            }

            return user.AccountLockedUntil.HasValue && user.AccountLockedUntil > DateTime.UtcNow;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking if account is locked: {UserId}", userId);
            throw;
        }
    }

    public async Task<bool> UpdateProfileImageAsync(Guid userId, string imageUrl, string currentUserId)
    {
        try
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                return false;
            }

            user.ProfileImageUrl = imageUrl;
            user.UpdatedAt = DateTime.UtcNow;

            await _userRepository.UpdateAsync(user);

            // Log activity
            await LogUserActivityAsync(userId, "PROFILE_IMAGE_UPDATED", "Profile image updated", "", "");

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating profile image for user: {UserId}", userId);
            throw;
        }
    }

    public async Task<bool> DeleteProfileImageAsync(Guid userId, string currentUserId)
    {
        try
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                return false;
            }

            user.ProfileImageUrl = null;
            user.UpdatedAt = DateTime.UtcNow;

            await _userRepository.UpdateAsync(user);

            // Log activity
            await LogUserActivityAsync(userId, "PROFILE_IMAGE_DELETED", "Profile image deleted", "", "");

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting profile image for user: {UserId}", userId);
            throw;
        }
    }

    public async Task<bool> UpdateUserNotesAsync(Guid userId, string notes, string currentUserId)
    {
        try
        {
            var user = await _userRepository.GetByIdAsync(userId);
            if (user == null)
            {
                return false;
            }

            user.Notes = notes;
            user.UpdatedAt = DateTime.UtcNow;

            await _userRepository.UpdateAsync(user);

            // Log activity
            await LogUserActivityAsync(userId, "USER_NOTES_UPDATED", $"Notes updated by {currentUserId}", "", "");

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating user notes for user: {UserId}", userId);
            throw;
        }
    }

    public async Task<bool> BulkUpdateUserStatusAsync(List<Guid> userIds, bool isActive, string currentUserId)
    {
        try
        {
            await _userRepository.BulkUpdateUserStatusAsync(userIds, isActive);

            // Log activity
            var action = isActive ? "BULK_USER_ACTIVATED" : "BULK_USER_DEACTIVATED";
            await LogUserActivityAsync(Guid.Empty, action, $"Bulk {(isActive ? "activated" : "deactivated")} {userIds.Count} users by {currentUserId}", "", "");

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error bulk updating user status");
            throw;
        }
    }

    public async Task<bool> BulkAssignRolesAsync(List<Guid> userIds, List<string> roles, string currentUserId)
    {
        try
        {
            foreach (var userId in userIds)
            {
                await AssignRolesToUserAsync(userId, roles);
            }

            // Log activity
            await LogUserActivityAsync(Guid.Empty, "BULK_ROLES_ASSIGNED", $"Bulk assigned roles to {userIds.Count} users by {currentUserId}", "", "");

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error bulk assigning roles");
            throw;
        }
    }

    public async Task<bool> BulkDeleteUsersAsync(List<Guid> userIds, string currentUserId)
    {
        try
        {
            await _userRepository.BulkDeleteUsersAsync(userIds);

            // Log activity
            await LogUserActivityAsync(Guid.Empty, "BULK_USERS_DELETED", $"Bulk deleted {userIds.Count} users by {currentUserId}", "", "");

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error bulk deleting users");
            throw;
        }
    }

    public async Task<List<AuditLog>> GetUserActivityAsync(Guid userId, int page = 1, int pageSize = 20)
    {
        try
        {
            var activities = await _auditLogRepository.GetByUserIdAsync(userId, page, pageSize);

            return activities.ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user activity: {UserId}", userId);
            throw;
        }
    }

    public async Task<bool> LogUserActivityAsync(Guid userId, string action, string details, string ipAddress, string userAgent)
    {
        try
        {
            var auditLog = new AuditLog
            {
                UserId = userId,
                Action = action,
                Details = details,
                IpAddress = ipAddress,
                UserAgent = userAgent,
                CreatedAt = DateTime.UtcNow
            };

            await _auditLogRepository.AddAsync(auditLog);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging user activity: {UserId}", userId);
            return false;
        }
    }

    // Helper methods
    private async Task AssignRolesToUserAsync(Guid userId, List<string> roleNames)
    {
        await _userRoleRepository.AssignRolesToUserAsync(userId, roleNames);
    }

    private async Task UpdateUserRolesAsync(Guid userId, List<string> roleNames)
    {
        await AssignRolesToUserAsync(userId, roleNames);
    }

    private UserDto MapToUserDto(User user)
    {
        try
        {
            _logger.LogInformation("🔍 [MAP-USER] Mapping user: {Username}, UserRoles count: {Count}", 
                user.Username, user.UserRoles?.Count ?? 0);
            
            if (user.UserRoles != null)
            {
                foreach (var userRole in user.UserRoles)
                {
                    _logger.LogInformation("🔍 [MAP-USER] UserRole: {RoleName}, RoleId: {RoleId}", 
                        userRole.Role?.Name, userRole.RoleId);
                }
            }
            else
            {
                _logger.LogWarning("⚠️ [MAP-USER] UserRoles is null for user: {Username}", user.Username);
            }

            var roles = user.UserRoles?.Select(ur => ur.Role?.Name)
                .Where(name => !string.IsNullOrEmpty(name))
                .Cast<string>()
                .ToList() ?? new List<string>();
            var isAdmin = user.UserRoles?.Any(ur => ur.Role?.Name == "Admin") ?? false;
            
            _logger.LogInformation("🔍 [MAP-USER] Mapped roles: {Roles}, IsAdmin: {IsAdmin}", 
                string.Join(", ", roles), isAdmin);

            return new UserDto
            {
                Id = user.Id,
                Username = user.Username,
                Email = user.Email,
                FirstName = user.FirstName,
                LastName = user.LastName,
                PhoneNumber = user.PhoneNumber,
                Department = user.Department,
                EmployeeId = user.EmployeeId,
                JobTitle = user.JobTitle,
                Address = user.Address,
                City = user.City,
                State = user.State,
                ZipCode = user.ZipCode,
                Country = user.Country,
                IsActive = user.IsActive,
                IsEmailVerified = user.IsEmailVerified,
                IsPhoneVerified = user.IsPhoneVerified,
                ProfileImageUrl = user.ProfileImageUrl,
                CreatedAt = user.CreatedAt,
                UpdatedAt = user.UpdatedAt,
                LastLoginAt = user.LastLoginAt,
                PasswordChangedAt = user.PasswordChangedAt,
                EmailVerifiedAt = user.EmailVerifiedAt,
                PhoneVerifiedAt = user.PhoneVerifiedAt,
                Roles = roles,
                Permissions = new UserPermissionsDto
                {
                    IsAdmin = isAdmin,
                    CanAccessER = isAdmin || user.Department?.ToLower() == "er",
                    CanAccessBilling = isAdmin || user.Department?.ToLower() == "billing",
                    CanManageUsers = isAdmin,
                    CanManageRoles = isAdmin,
                    CanViewAuditLogs = isAdmin,
                    CanManageSystemSettings = isAdmin
                }
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [MAP-USER] Error mapping user: {Username}", user.Username);
            throw;
        }
    }

    private string HashPassword(string password)
    {
        return BCrypt.Net.BCrypt.HashPassword(password);
    }

    private bool VerifyPassword(string password, string hash)
    {
        return BCrypt.Net.BCrypt.Verify(password, hash);
    }

    private string GenerateSecureToken()
    {
        using var rng = RandomNumberGenerator.Create();
        var bytes = new byte[32];
        rng.GetBytes(bytes);
        return Convert.ToBase64String(bytes);
    }

    // Placeholder methods for verification (to be implemented)
    public async Task<bool> VerifyEmailAsync(Guid userId, string token)
    {
        // TODO: Implement email verification
        return await Task.FromResult(true);
    }

    public async Task<bool> VerifyPhoneAsync(Guid userId, string token)
    {
        // TODO: Implement phone verification
        return await Task.FromResult(true);
    }

    public async Task<string> GenerateEmailVerificationTokenAsync(Guid userId)
    {
        // TODO: Implement email verification token generation
        return await Task.FromResult("email-verification-token");
    }

    public async Task<string> GeneratePhoneVerificationTokenAsync(Guid userId)
    {
        // TODO: Implement phone verification token generation
        return await Task.FromResult("phone-verification-token");
    }

    public async Task<List<string>> GetUserRolesAsync(Guid userId)
    {
        try
        {
            var userRoles = await _userRoleRepository.GetByUserIdAsync(userId);
            var roleNames = userRoles.Select(ur => ur.Role.Name).ToList();

            return roleNames;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user roles for user: {UserId}", userId);
            throw;
        }
    }

    public async Task<List<UserDto>> GetAllUsersForDebugAsync()
    {
        try
        {
            var users = await _userRepository.GetUsersWithRolesAsync();

            var userDtos = users.Select(u => MapToUserDto(u)).ToList();
            return userDtos;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting all users for debug");
            throw;
        }
    }
}
