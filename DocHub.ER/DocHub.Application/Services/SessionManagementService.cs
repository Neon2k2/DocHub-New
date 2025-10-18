using DocHub.Core.Interfaces;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Core.Entities;
using DocHub.Shared.DTOs.Common;
using DocHub.Shared.DTOs.Users;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Security.Cryptography;
using System.Text;

namespace DocHub.Application.Services;

public class SessionManagementService : ISessionManagementService
{
    private readonly IUserSessionRepository _userSessionRepository;
    private readonly IAuditLogRepository _auditLogRepository;
    private readonly ILogger<SessionManagementService> _logger;
    private readonly ICacheService _cacheService;

    public SessionManagementService(IUserSessionRepository userSessionRepository, IAuditLogRepository auditLogRepository, ILogger<SessionManagementService> logger, ICacheService cacheService)
    {
        _userSessionRepository = userSessionRepository;
        _auditLogRepository = auditLogRepository;
        _logger = logger;
        _cacheService = cacheService;
    }

    public async Task<UserSessionDto> CreateSessionAsync(Guid userId, string sessionToken, string refreshToken, string ipAddress, string userAgent, string? deviceName = null)
    {
        try
        {
            var deviceInfo = ParseUserAgent(userAgent);
            var expiresAt = DateTime.UtcNow.AddHours(24); // 24 hour session

            var session = new UserSession
            {
                UserId = userId,
                SessionToken = sessionToken,
                RefreshToken = refreshToken,
                IpAddress = ipAddress,
                UserAgent = userAgent,
                DeviceName = deviceName ?? deviceInfo.DeviceName,
                DeviceType = deviceInfo.DeviceType,
                BrowserName = deviceInfo.BrowserName,
                OperatingSystem = deviceInfo.OperatingSystem,
                CreatedAt = DateTime.UtcNow,
                LastActivityAt = DateTime.UtcNow,
                ExpiresAt = expiresAt,
                IsActive = true
            };

            await _userSessionRepository.AddAsync(session);

            return MapToUserSessionDto(session);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating session for user: {UserId}", userId);
            throw;
        }
    }

    public async Task<bool> UpdateSessionActivityAsync(Guid sessionId, string ipAddress, string userAgent)
    {
        try
        {
            var session = await _userSessionRepository.GetByIdAsync(sessionId);
            if (session == null || !session.IsActive || session.ExpiresAt <= DateTime.UtcNow || session.LoggedOutAt != null)
            {
                return false;
            }

            session.LastActivityAt = DateTime.UtcNow;
            session.IpAddress = ipAddress;
            session.UserAgent = userAgent;

            await _userSessionRepository.UpdateAsync(session);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating session activity: {SessionId}", sessionId);
            throw;
        }
    }

    public async Task<bool> TerminateSessionAsync(Guid sessionId, string reason, string currentUserId)
    {
        try
        {
            var session = await _userSessionRepository.GetByIdAsync(sessionId);
            if (session == null)
            {
                return false;
            }

            session.IsActive = false;
            session.LoggedOutAt = DateTime.UtcNow;

            await _userSessionRepository.UpdateAsync(session);

            // Log activity
            await LogSessionActivityAsync(session.UserId, "SESSION_TERMINATED", $"Session terminated by {currentUserId}. Reason: {reason}", session.IpAddress, session.UserAgent);

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error terminating session: {SessionId}", sessionId);
            throw;
        }
    }

    public async Task<bool> TerminateAllUserSessionsAsync(Guid userId, string reason, string currentUserId, bool excludeCurrentSession = true)
    {
        try
        {
            var sessions = await _userSessionRepository.GetByUserIdAsync(userId);
            var activeSessions = sessions.Where(s => s.IsActive).ToList();

            if (excludeCurrentSession)
            {
                // Find current session by checking recent activity
                var currentSession = activeSessions
                    .Where(s => s.LastActivityAt > DateTime.UtcNow.AddMinutes(-5))
                    .OrderByDescending(s => s.LastActivityAt)
                    .FirstOrDefault();

                if (currentSession != null)
                {
                    activeSessions.Remove(currentSession);
                }
            }

            foreach (var session in activeSessions)
            {
                session.IsActive = false;
                session.LoggedOutAt = DateTime.UtcNow;
                await _userSessionRepository.UpdateAsync(session);
            }

            // Log activity
            await LogSessionActivityAsync(userId, "ALL_SESSIONS_TERMINATED", $"All sessions terminated by {currentUserId}. Reason: {reason}", "", "");

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error terminating all user sessions: {UserId}", userId);
            throw;
        }
    }

    public async Task<bool> TerminateExpiredSessionsAsync()
    {
        try
        {
            var expiredSessions = await _userSessionRepository.GetExpiredSessionsAsync();

            foreach (var session in expiredSessions)
            {
                session.IsActive = false;
                session.LoggedOutAt = DateTime.UtcNow;
                await _userSessionRepository.UpdateAsync(session);
            }

            var count = expiredSessions.Count();
            _logger.LogInformation("Terminated {Count} expired sessions", count);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error terminating expired sessions");
            throw;
        }
    }

    public async Task<PaginatedResponse<UserSessionDto>> GetSessionsAsync(GetSessionsRequest request)
    {
        try
        {
            // Use repository method instead of direct DbContext
            var allSessions = await _userSessionRepository.GetIncludingAsync();
            var query = allSessions.AsQueryable();

            // Apply filters
            if (request.UserId.HasValue)
            {
                query = query.Where(s => s.UserId == request.UserId.Value);
            }

            if (request.IsActive.HasValue)
            {
                query = query.Where(s => s.IsActive == request.IsActive.Value);
            }

            if (!string.IsNullOrEmpty(request.DeviceType))
            {
                query = query.Where(s => s.DeviceType == request.DeviceType);
            }

            if (!string.IsNullOrEmpty(request.IpAddress))
            {
                query = query.Where(s => s.IpAddress == request.IpAddress);
            }

            // Apply sorting
            query = request.SortBy?.ToLower() switch
            {
                "createdat" => request.SortDirection == "asc" ? query.OrderBy(s => s.CreatedAt) : query.OrderByDescending(s => s.CreatedAt),
                "lastactivity" => request.SortDirection == "asc" ? query.OrderBy(s => s.LastActivityAt) : query.OrderByDescending(s => s.LastActivityAt),
                "expiresat" => request.SortDirection == "asc" ? query.OrderBy(s => s.ExpiresAt) : query.OrderByDescending(s => s.ExpiresAt),
                "username" => request.SortDirection == "asc" ? query.OrderBy(s => s.User.Username) : query.OrderByDescending(s => s.User.Username),
                _ => request.SortDirection == "asc" ? query.OrderBy(s => s.LastActivityAt) : query.OrderByDescending(s => s.LastActivityAt)
            };

            var totalCount = query.Count();
            var sessions = query
                .Skip((request.Page - 1) * request.PageSize)
                .Take(request.PageSize)
                .Select(s => MapToUserSessionDto(s))
                .ToList();

            return new PaginatedResponse<UserSessionDto>
            {
                Items = sessions,
                TotalCount = totalCount,
                Page = request.Page,
                PageSize = request.PageSize,
                TotalPages = (int)Math.Ceiling((double)totalCount / request.PageSize)
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting sessions");
            throw;
        }
    }

    public async Task<UserSessionDto?> GetSessionByIdAsync(Guid sessionId)
    {
        try
        {
            var session = await _userSessionRepository.GetFirstIncludingAsync(s => s.Id == sessionId, s => s.User);

            return session != null ? MapToUserSessionDto(session) : null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting session by ID: {SessionId}", sessionId);
            throw;
        }
    }

    public async Task<List<UserSessionDto>> GetUserSessionsAsync(Guid userId, bool activeOnly = true)
    {
        try
        {
            var sessions = await _userSessionRepository.GetIncludingAsync(s => s.UserId == userId, s => s.User);

            if (activeOnly)
            {
                sessions = sessions.Where(s => s.IsActive && s.ExpiresAt > DateTime.UtcNow && s.LoggedOutAt == null);
            }

            var orderedSessions = sessions
                .OrderByDescending(s => s.LastActivityAt)
                .Select(MapToUserSessionDto)
                .ToList();

            return orderedSessions;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user sessions: {UserId}", userId);
            throw;
        }
    }

    public async Task<List<UserSessionDto>> GetActiveSessionsAsync()
    {
        try
        {
            var sessions = await _userSessionRepository.GetActiveSessionsAsync();

            return sessions.Select(MapToUserSessionDto).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active sessions");
            throw;
        }
    }

    public async Task<List<UserSessionDto>> GetExpiredSessionsAsync()
    {
        try
        {
            var sessions = await _userSessionRepository.GetExpiredSessionsAsync();

            return sessions.Select(MapToUserSessionDto).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting expired sessions");
            throw;
        }
    }

    public async Task<SessionStatsDto> GetSessionStatsAsync()
    {
        const string cacheKey = "session_stats";
        try
        {
            var cachedStats = await _cacheService.GetAsync<SessionStatsDto>(cacheKey);
            if (cachedStats != null)
            {
                _logger.LogDebug("📊 [SESSION-STATS] Retrieved from cache");
                return cachedStats;
            }

            var now = DateTime.UtcNow;
            var today = now.Date;
            var weekStart = today.AddDays(-(int)today.DayOfWeek);
            var monthStart = new DateTime(today.Year, today.Month, 1);

            var totalSessions = await _userSessionRepository.CountAsync();
            var activeSessions = await _userSessionRepository.GetActiveSessionCountAsync();
            var expiredSessions = await _userSessionRepository.CountAsync(s => s.ExpiresAt <= now || s.LoggedOutAt != null);

            // Time-based stats
            var todaySessions = await _userSessionRepository.GetSessionsCountByDateRangeAsync(today, today.AddDays(1));
            var weekSessions = await _userSessionRepository.GetSessionsCountByDateRangeAsync(weekStart, weekStart.AddDays(7));
            var monthSessions = await _userSessionRepository.GetSessionsCountByDateRangeAsync(monthStart, monthStart.AddMonths(1));

            // Unique users
            var todayUsers = await _userSessionRepository.GetUniqueUsersCountByDateRangeAsync(today, today.AddDays(1));
            var weekUsers = await _userSessionRepository.GetUniqueUsersCountByDateRangeAsync(weekStart, weekStart.AddDays(7));
            var monthUsers = await _userSessionRepository.GetUniqueUsersCountByDateRangeAsync(monthStart, monthStart.AddMonths(1));

            // Distribution data
            var deviceTypes = await _userSessionRepository.GetSessionsByDeviceTypeAsync();
            var browsers = await _userSessionRepository.GetSessionsByBrowserAsync();
            var operatingSystems = await _userSessionRepository.GetSessionsByOperatingSystemAsync();
            var departments = await _userSessionRepository.GetSessionsByDepartmentAsync();
            var hourlyDistribution = await _userSessionRepository.GetSessionsByHourAsync(today);
            
            // Duration calculations
            var activeSessionsForStats = await _userSessionRepository.GetActiveSessionsForStatsAsync();
            var durations = activeSessionsForStats
                .Select(tuple => tuple.Item1 - tuple.Item2)
                .ToList();

            var averageDuration = durations.Any() ? TimeSpan.FromSeconds(durations.Average(d => d.TotalSeconds)) : TimeSpan.Zero;
            var longestSession = durations.Any() ? durations.Max() : TimeSpan.Zero;

            var stats = new SessionStatsDto
            {
                TotalSessions = totalSessions,
                TotalActiveSessions = activeSessions,
                ActiveSessions = activeSessions,
                ExpiredSessions = expiredSessions,
                TotalSessionsToday = todaySessions,
                TotalSessionsThisWeek = weekSessions,
                TotalSessionsThisMonth = monthSessions,
                UniqueUsersToday = todayUsers,
                UniqueUsersThisWeek = weekUsers,
                UniqueUsersThisMonth = monthUsers,
                SessionsByDeviceType = deviceTypes,
                SessionsByBrowser = browsers,
                SessionsByOperatingSystem = operatingSystems,
                SessionsByDepartment = departments,
                SessionsByHour = hourlyDistribution,
                AverageSessionDuration = FormatDuration(averageDuration),
                LongestActiveSession = FormatDuration(longestSession)
            };

            // Cache for 2 minutes since session stats are frequently updated
            await _cacheService.SetAsync(cacheKey, stats, TimeSpan.FromMinutes(2));
            _logger.LogInformation("📊 [SESSION-STATS] Cached new stats for 2 minutes");

            return stats;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting session stats: {Message}", ex.Message);
            
            // Return a fallback stats object with minimal information
            var fallbackStats = new SessionStatsDto
            {
                TotalSessions = await _userSessionRepository.CountAsync(),
                TotalActiveSessions = await _userSessionRepository.GetActiveSessionCountAsync(),
                ActiveSessions = await _userSessionRepository.GetActiveSessionCountAsync(),
                ExpiredSessions = 0,
                TotalSessionsToday = 0,
                TotalSessionsThisWeek = 0,
                TotalSessionsThisMonth = 0,
                UniqueUsersToday = 0,
                UniqueUsersThisWeek = 0,
                UniqueUsersThisMonth = 0,
                SessionsByDeviceType = new Dictionary<string, int>(),
                SessionsByBrowser = new Dictionary<string, int>(),
                SessionsByOperatingSystem = new Dictionary<string, int>(),
                SessionsByDepartment = new Dictionary<string, int>(),
                SessionsByHour = new Dictionary<string, int>(),
                AverageSessionDuration = "0m",
                LongestActiveSession = "0m"
            };

            // Cache the fallback stats for a shorter duration
            await _cacheService.SetAsync(cacheKey, fallbackStats, TimeSpan.FromSeconds(30));
            _logger.LogWarning("⚠️ [SESSION-STATS] Using fallback stats due to error");
            return fallbackStats;
        }
    }

    public async Task<int> GetActiveSessionCount()
    {
        try
        {
            return await _userSessionRepository.GetActiveSessionCountAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active session count");
            throw;
        }
    }

    public async Task<int> GetUserActiveSessionCount(Guid userId)
    {
        try
        {
            return await _userSessionRepository.GetActiveSessionCountByUserIdAsync(userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user active session count: {UserId}", userId);
            throw;
        }
    }

    public async Task<TimeSpan> GetAverageSessionDurationAsync()
    {
        try
        {
            var allSessions = await _userSessionRepository.GetIncludingAsync();
            var sessions = allSessions
                .Where(s => s.IsActive && s.ExpiresAt > DateTime.UtcNow && s.LoggedOutAt == null)
                .Select(s => new { s.LastActivityAt, s.CreatedAt })
                .ToList();

            var durations = sessions.Select(s => s.LastActivityAt - s.CreatedAt).ToList();
            return durations.Any() ? TimeSpan.FromSeconds(durations.Average(d => d.TotalSeconds)) : TimeSpan.Zero;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting average session duration");
            throw;
        }
    }

    public async Task<TimeSpan> GetLongestActiveSessionAsync()
    {
        try
        {
            var sessions = await _userSessionRepository.GetIncludingAsync();
            var sessionData = sessions
                .Where(s => s.IsActive && s.ExpiresAt > DateTime.UtcNow && s.LoggedOutAt == null)
                .Select(s => new { s.LastActivityAt, s.CreatedAt })
                .ToList();

            var durations = sessionData.Select(s => s.LastActivityAt - s.CreatedAt).ToList();
            return durations.Any() ? durations.Max() : TimeSpan.Zero;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting longest active session");
            throw;
        }
    }

    public async Task<bool> IsSessionValidAsync(Guid sessionId)
    {
        try
        {
            var session = await _userSessionRepository.GetByIdAsync(sessionId);
            return session != null && session.IsActive && session.ExpiresAt > DateTime.UtcNow && session.LoggedOutAt == null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating session: {SessionId}", sessionId);
            throw;
        }
    }

    public async Task<bool> IsSessionActiveAsync(Guid sessionId)
    {
        try
        {
            var session = await _userSessionRepository.GetByIdAsync(sessionId);
            return session != null && session.IsActive;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking if session is active: {SessionId}", sessionId);
            throw;
        }
    }

    public async Task<bool> ValidateSessionTokenAsync(string sessionToken)
    {
        try
        {
            var session = await _userSessionRepository.GetBySessionIdAsync(sessionToken);
            
            return session != null && session.IsActive && session.ExpiresAt > DateTime.UtcNow && session.LoggedOutAt == null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating session token");
            throw;
        }
    }

    public async Task<UserSessionDto?> GetSessionByTokenAsync(string sessionToken)
    {
        try
        {
            var session = await _userSessionRepository.GetBySessionIdAsync(sessionToken);

            return session != null ? MapToUserSessionDto(session) : null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting session by token");
            throw;
        }
    }







    public async Task<bool> IsSuspiciousActivityAsync(string ipAddress, Guid userId)
    {
        try
        {
            // Check for multiple failed login attempts from same IP
            var auditLogs = await _auditLogRepository.GetAllAsync();
            var recentFailedAttempts = auditLogs
                .Where(a => a.IpAddress == ipAddress && 
                           a.Action == "LOGIN_FAILED" && 
                           a.CreatedAt > DateTime.UtcNow.AddHours(1))
                .Count();

            // Check for multiple sessions from different locations
            var sessions = await _userSessionRepository.GetIncludingAsync();
            var recentSessions = sessions
                .Where(s => s.UserId == userId && 
                           s.CreatedAt > DateTime.UtcNow.AddHours(24) &&
                           s.IpAddress != ipAddress)
                .Count();

            return recentFailedAttempts > 5 || recentSessions > 3;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error checking suspicious activity");
            throw;
        }
    }

    public async Task<bool> BlockSuspiciousSessionsAsync(string ipAddress)
    {
        try
        {
            var sessions = await _userSessionRepository.GetSessionsByIpAddressAsync(ipAddress);
            var activeSessions = sessions.Where(s => s.IsActive).ToList();

            foreach (var session in sessions)
            {
                session.IsActive = false;
                session.LoggedOutAt = DateTime.UtcNow;
            }

            // Repository methods handle saving automatically

            var sessionCount = sessions.Count();
            _logger.LogWarning("Blocked {Count} suspicious sessions from IP: {IpAddress}", sessionCount, ipAddress);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error blocking suspicious sessions");
            throw;
        }
    }

    public async Task<List<UserSessionDto>> GetSessionsByIpAddressAsync(string ipAddress)
    {
        try
        {
            var allSessions = await _userSessionRepository.GetIncludingAsync();
            var sessions = allSessions
                .Where(s => s.IpAddress == ipAddress)
                .OrderByDescending(s => s.CreatedAt)
                .Select(s => MapToUserSessionDto(s))
                .ToList();

            return sessions;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting sessions by IP address: {IpAddress}", ipAddress);
            throw;
        }
    }

    public async Task<List<UserSessionDto>> GetSessionsByDeviceTypeAsync(string deviceType)
    {
        try
        {
            var sessions = await _userSessionRepository.GetIncludingAsync(
                s => s.DeviceType == deviceType,
                s => s.User
            );
            var orderedSessions = sessions.OrderByDescending(s => s.CreatedAt).Select(MapToUserSessionDto).ToList();

            return orderedSessions;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting sessions by device type: {DeviceType}", deviceType);
            throw;
        }
    }


    public async Task<bool> CleanupOldSessionsAsync(int daysOld = 30)
    {
        try
        {
            var cutoffDate = DateTime.UtcNow.AddDays(-daysOld);
            var oldSessions = await _userSessionRepository.FindAsync(s => s.CreatedAt < cutoffDate);

            foreach (var session in oldSessions)
            {
                session.IsActive = false;
                session.LoggedOutAt = DateTime.UtcNow;
            }

            // Repository methods handle saving automatically

            var oldCount = oldSessions.Count();
            _logger.LogInformation("Cleaned up {Count} old sessions", oldCount);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cleaning up old sessions");
            throw;
        }
    }

    public async Task<bool> CleanupInactiveSessionsAsync(int hoursInactive = 24)
    {
        try
        {
            var cutoffTime = DateTime.UtcNow.AddHours(-hoursInactive);
            var inactiveSessions = await _userSessionRepository.FindAsync(s => s.IsActive && s.LastActivityAt < cutoffTime);

            foreach (var session in inactiveSessions)
            {
                session.IsActive = false;
                session.LoggedOutAt = DateTime.UtcNow;
            }

            // Repository methods handle saving automatically

            var inactiveCount = inactiveSessions.Count();
            _logger.LogInformation("Cleaned up {Count} inactive sessions", inactiveCount);
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error cleaning up inactive sessions");
            throw;
        }
    }

    public async Task<List<UserSessionDto>> GetConcurrentSessionsAsync(Guid userId)
    {
        try
        {
            var allSessions = await _userSessionRepository.GetIncludingAsync();
            var sessions = allSessions
                .Where(s => s.UserId == userId && s.IsActive && s.ExpiresAt > DateTime.UtcNow && s.LoggedOutAt == null)
                .OrderByDescending(s => s.LastActivityAt)
                .ToList();

            return sessions.Select(MapToUserSessionDto).ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting concurrent sessions: {UserId}", userId);
            throw;
        }
    }

    public async Task<bool> EnforceSessionLimitAsync(Guid userId, int maxSessions = 5)
    {
        try
        {
            var allSessions = await _userSessionRepository.GetIncludingAsync();
            var activeSessions = allSessions
                .Where(s => s.UserId == userId && s.IsActive && s.ExpiresAt > DateTime.UtcNow && s.LoggedOutAt == null)
                .OrderBy(s => s.LastActivityAt)
                .ToList();

            if (activeSessions.Count <= maxSessions)
            {
                return true;
            }

            // Terminate oldest sessions
            var sessionsToTerminate = activeSessions.Take(activeSessions.Count - maxSessions);
            foreach (var session in sessionsToTerminate)
            {
                session.IsActive = false;
                session.LoggedOutAt = DateTime.UtcNow;
            }

            // Repository methods handle saving automatically

            _logger.LogInformation("Enforced session limit for user {UserId}, terminated {Count} sessions", userId, sessionsToTerminate.Count());
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error enforcing session limit: {UserId}", userId);
            throw;
        }
    }

    public async Task<List<UserSessionDto>> GetSessionsByTimeRangeAsync(DateTime startTime, DateTime endTime)
    {
        try
        {
            var allSessions = await _userSessionRepository.GetIncludingAsync();
            var sessions = allSessions
                .Where(s => s.CreatedAt >= startTime && s.CreatedAt <= endTime)
                .OrderByDescending(s => s.CreatedAt)
                .Select(s => MapToUserSessionDto(s))
                .ToList();

            return sessions;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting sessions by time range");
            throw;
        }
    }

    // Helper methods
    private UserSessionDto MapToUserSessionDto(UserSession session)
    {
        return new UserSessionDto
        {
            Id = session.Id,
            SessionId = session.Id.ToString(),
            UserId = session.UserId,
            UserName = session.User?.Username ?? "Unknown",
            UserEmail = session.User?.Email ?? "Unknown",
            FirstName = session.User?.FirstName ?? "Unknown",
            LastName = session.User?.LastName ?? "Unknown",
            Department = session.User?.Department ?? "Unknown",
            IpAddress = session.IpAddress,
            UserAgent = session.UserAgent,
            DeviceName = session.DeviceName,
            DeviceType = session.DeviceType,
            BrowserName = session.BrowserName,
            OperatingSystem = session.OperatingSystem,
            DeviceInfo = $"{session.DeviceType} - {session.BrowserName}",
            CreatedAt = session.CreatedAt,
            LoginAt = session.CreatedAt,
            LastActivityAt = session.LastActivityAt,
            ExpiresAt = session.ExpiresAt,
            LoggedOutAt = session.LoggedOutAt,
            IsActive = session.IsActive,
            IsExpired = session.IsExpired,
            SessionDuration = session.LastActivityAt - session.CreatedAt,
            Location = GetLocationFromIp(session.IpAddress)
        };
    }


    private (string DeviceName, string DeviceType, string BrowserName, string OperatingSystem) ParseUserAgent(string userAgent)
    {
        // Simplified user agent parsing - in production, use a proper library
        var deviceType = "Desktop";
        var browserName = "Unknown";
        var operatingSystem = "Unknown";

        if (userAgent.Contains("Mobile") || userAgent.Contains("Android") || userAgent.Contains("iPhone"))
        {
            deviceType = "Mobile";
        }
        else if (userAgent.Contains("Tablet") || userAgent.Contains("iPad"))
        {
            deviceType = "Tablet";
        }

        if (userAgent.Contains("Chrome"))
            browserName = "Chrome";
        else if (userAgent.Contains("Firefox"))
            browserName = "Firefox";
        else if (userAgent.Contains("Safari"))
            browserName = "Safari";
        else if (userAgent.Contains("Edge"))
            browserName = "Edge";

        if (userAgent.Contains("Windows"))
            operatingSystem = "Windows";
        else if (userAgent.Contains("Mac"))
            operatingSystem = "macOS";
        else if (userAgent.Contains("Linux"))
            operatingSystem = "Linux";
        else if (userAgent.Contains("Android"))
            operatingSystem = "Android";
        else if (userAgent.Contains("iOS"))
            operatingSystem = "iOS";

        return (deviceType, deviceType, browserName, operatingSystem);
    }

    private string? GetLocationFromIp(string ipAddress)
    {
        // TODO: Implement IP geolocation lookup
        return null;
    }

    private string FormatDuration(TimeSpan duration)
    {
        if (duration == TimeSpan.Zero)
            return "0m";

        var totalHours = (int)duration.TotalHours;
        var minutes = duration.Minutes;
        var seconds = duration.Seconds;

        if (totalHours > 0)
            return $"{totalHours}h {minutes}m";
        else if (minutes > 0)
            return $"{minutes}m {seconds}s";
        else
            return $"{seconds}s";
    }

    private async Task<bool> LogSessionActivityAsync(Guid userId, string action, string details, string ipAddress, string userAgent)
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
            // Repository methods handle saving automatically

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error logging session activity: {UserId}", userId);
            return false;
        }
    }

    public async Task<List<LoginHistoryDto>> GetUserLoginHistoryAsync(Guid userId, int page = 1, int pageSize = 20)
    {
        try
        {
            var skip = (page - 1) * pageSize;
            
            var allSessions = await _userSessionRepository.GetIncludingAsync();
            var sessions = allSessions
                .Where(s => s.UserId == userId)
                .OrderByDescending(s => s.CreatedAt)
                .Skip(skip)
                .Take(pageSize)
                .ToList();

            var loginHistory = sessions.Select(session => new LoginHistoryDto
            {
                Id = session.Id,
                UserId = session.UserId,
                UserName = session.User?.Username ?? "Unknown",
                UserEmail = session.User?.Email ?? "Unknown",
                IpAddress = session.IpAddress,
                UserAgent = session.UserAgent,
                DeviceName = session.DeviceName,
                DeviceType = session.DeviceType,
                BrowserName = session.BrowserName,
                OperatingSystem = session.OperatingSystem,
                LoginAt = session.CreatedAt,
                LogoutAt = session.LoggedOutAt,
                SessionDuration = session.LoggedOutAt.HasValue ? 
                    session.LoggedOutAt.Value - session.CreatedAt : 
                    DateTime.UtcNow - session.CreatedAt,
                IsSuccessful = true, // Assuming all sessions in the table are successful
                FailureReason = null,
                Location = null // Could be enhanced with IP geolocation
            }).ToList();

            return loginHistory;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user login history: {UserId}", userId);
            throw;
        }
    }

    public async Task<int> GetActiveSessionCountAsync()
    {
        try
        {
            return await _userSessionRepository.GetActiveSessionCountAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting active session count");
            throw;
        }
    }

    public async Task<int> GetUserActiveSessionCountAsync(Guid userId)
    {
        try
        {
            return await _userSessionRepository.GetActiveSessionCountByUserIdAsync(userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user active session count: {UserId}", userId);
            throw;
        }
    }
}
