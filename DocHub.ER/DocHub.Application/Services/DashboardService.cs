using DocHub.Core.Interfaces;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Core.Entities;
using DocHub.Shared.DTOs.Dashboard;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Linq.Expressions;

namespace DocHub.Application.Services;

public class DashboardService : IDashboardService
{
    private readonly ILogger<DashboardService> _logger;
    private readonly ICacheService _cacheService;
    private readonly IGeneratedDocumentRepository _generatedDocumentRepository;
    private readonly IEmailJobRepository _emailJobRepository;
    private readonly IUserRepository _userRepository;
    private readonly ILetterTypeDefinitionRepository _letterTypeRepository;

    public DashboardService(ILogger<DashboardService> logger, ICacheService cacheService, IGeneratedDocumentRepository generatedDocumentRepository, IEmailJobRepository emailJobRepository, IUserRepository userRepository, ILetterTypeDefinitionRepository letterTypeRepository)
    {
        _logger = logger;
        _cacheService = cacheService;
        _generatedDocumentRepository = generatedDocumentRepository;
        _emailJobRepository = emailJobRepository;
        _userRepository = userRepository;
        _letterTypeRepository = letterTypeRepository;
    }

    public async Task<DashboardStatsDto> GetDashboardStatsAsync(string module, string? userId = null, bool isAdmin = false)
    {
        try
        {
            _logger.LogDebug("Getting dashboard stats for module: {Module}, UserId: {UserId}, IsAdmin: {IsAdmin}", module, userId, isAdmin);

            var cacheKey = $"dashboard:{module}:{userId ?? "all"}:{isAdmin}";
            
            // Completely disable caching for debugging
            var now = DateTime.UtcNow;
            var startOfMonth = new DateTime(now.Year, now.Month, 1);

            _logger.LogDebug("Calculating stats for {Module} at {Timestamp}", module, now);

            // Get user context for role-based filtering
            var currentUser = userId != null ? await _userRepository.GetByIdAsync(Guid.Parse(userId)) : null;
            var userDepartment = currentUser?.Department ?? "ER";
            
            // Determine data scope based on user role and module
            var dataScope = DetermineDataScope(module, isAdmin, userDepartment);
            _logger.LogInformation("📊 [DASHBOARD-FILTER] Data scope determined: {DataScope} for user {UserId} (Admin: {IsAdmin}, Department: {Department})", 
                dataScope, userId, isAdmin, userDepartment);

            // Execute queries sequentially to avoid DbContext threading issues
            var (totalUsers, activeUsers, activeSessions, newJoiningsThisMonth, relievedThisMonth) = await GetUserStatisticsAsync(startOfMonth, dataScope);
            var (totalLetterTypes, activeLetterTypes) = await GetLetterTypeStatisticsAsync(dataScope);
            var userGuid = !string.IsNullOrEmpty(userId) && Guid.TryParse(userId, out var parsedUserId)
                ? parsedUserId
                : (Guid?)null;

            var (totalDocuments, totalEmailJobs, pendingEmails, approvedEmails) = await GetDocumentEmailStatisticsAsync();
            var recentActivities = await GetRecentActivitiesAsync(userId, isAdmin, dataScope);
            
            // Simple uptime calculation
            var systemUptime = 99.9m;

            // Retention policy constants
            const int excelRetentionHours = 1;
            const int generatedRetentionDays = 3;
            const int documentRetentionDays = 3;

            // Compute current availability counts from disk
            var excelAvailableCount = CountFilesNewerThan(Path.Combine("uploads", "excel"), TimeSpan.FromHours(excelRetentionHours));
            var generatedAvailableCount = CountFilesNewerThan(Path.Combine("uploads", "generated"), TimeSpan.FromDays(generatedRetentionDays));
            var documentsAvailableCount = CountFilesNewerThan(Path.Combine("uploads", "document"), TimeSpan.FromDays(documentRetentionDays));

            var stats = new DashboardStatsDto
            {
                TotalUsers = totalUsers,
                ActiveUsers = activeUsers,
                SystemUptime = systemUptime,
                ActiveSessions = activeSessions,
                NewJoiningsThisMonth = newJoiningsThisMonth,
                RelievedThisMonth = relievedThisMonth,
                TotalProjects = totalLetterTypes,
                ActiveProjects = activeLetterTypes,
                TotalHoursThisMonth = 0, // Not applicable for ER module
                BillableHours = 0, // Not applicable for ER module
                PendingTimesheets = 0, // Not applicable for ER module
                ApprovedTimesheets = 0, // Not applicable for ER module
                TotalRevenue = totalDocuments * 10.0m, // $10 per document
                // Proper email statistics
                TotalEmails = totalEmailJobs,
                PendingEmails = pendingEmails,
                DeliveredEmails = approvedEmails, // Use approved emails as delivered
                FailedEmails = totalEmailJobs - pendingEmails - approvedEmails,
                // Proper document statistics
                TotalDocuments = totalDocuments,
                RecentActivities = recentActivities,
                // Retention policy exposure
                ExcelRetentionHours = excelRetentionHours,
                GeneratedRetentionDays = generatedRetentionDays,
                DocumentRetentionDays = documentRetentionDays,
                ExcelAvailableCount = excelAvailableCount,
                GeneratedAvailableCount = generatedAvailableCount,
                DocumentsAvailableCount = documentsAvailableCount
            };

            _logger.LogInformation("✅ [DASHBOARD-STATS] Dashboard stats calculated successfully for module: {Module}", module);
            _logger.LogInformation("🔍 [DASHBOARD-STATS] Final stats - TotalUsers: {TotalUsers}, ActiveUsers: {ActiveUsers}, TotalProjects: {TotalProjects}, ActiveProjects: {ActiveProjects}, BillableHours: {BillableHours}, PendingTimesheets: {PendingTimesheets}", 
                stats.TotalUsers, stats.ActiveUsers, stats.TotalProjects, stats.ActiveProjects, stats.BillableHours, stats.PendingTimesheets);
            return stats;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [DASHBOARD-STATS] Error getting dashboard stats for module: {Module}", module);
            throw;
        }
    }

    private string DetermineDataScope(string module, bool isAdmin, string userDepartment)
    {
        // ER Users: Only see ER data regardless of module
        if (!isAdmin && userDepartment == "ER")
        {
            return "ER";
        }
        
        // Admin Users: See data based on current module
        if (isAdmin)
        {
            return module?.ToLower() switch
            {
                "er" => "ER",
                "billing" => "Billing",
                _ => "ER" // Default to ER
            };
        }
        
        // Non-admin users in other departments (for future use)
        return userDepartment;
    }

    public async Task<IEnumerable<DocumentRequestDto>> GetDocumentRequestsAsync(GetDocumentRequestsRequest request)
    {
        try
        {
            _logger.LogInformation("📋 [DOCUMENT-REQUESTS] Getting document requests with filters: DocumentType={DocumentType}, Status={Status}, EmployeeId={EmployeeId}", 
                request.DocumentType, request.Status, request.EmployeeId);

            var query = _generatedDocumentRepository.GetQueryable();

            // Apply filters
            if (!string.IsNullOrEmpty(request.DocumentType))
            {
                query = query.Where(gd => gd.LetterTypeDefinition.DisplayName.Contains(request.DocumentType));
            }

            if (!string.IsNullOrEmpty(request.Status))
            {
                // Map status to email job status
                var emailJobStatus = MapDocumentStatusToEmailStatus(request.Status);
                query = query.Where(gd => gd.EmailJobs.Any(ej => ej.Status == emailJobStatus));
            }

            if (!string.IsNullOrEmpty(request.EmployeeId))
            {
                // This would need to be implemented based on how employee data is stored
                // For now, we'll use the ExcelUploadId as a proxy
                if (Guid.TryParse(request.EmployeeId, out var employeeGuid))
                {
                    query = query.Where(gd => gd.ExcelUploadId == employeeGuid);
                }
            }

            // First, let's check if there are any documents at all
            var totalDocuments = await _generatedDocumentRepository.CountAsync();
            _logger.LogInformation("📋 [DOCUMENT-REQUESTS] Total documents in database: {Count}", totalDocuments);

            if (totalDocuments == 0)
            {
                _logger.LogInformation("📋 [DOCUMENT-REQUESTS] No documents found in database, returning empty list");
                return new List<DocumentRequestDto>();
            }

            _logger.LogDebug("📋 [DOCUMENT-REQUESTS] Query built, executing with pagination: Page={Page}, Limit={Limit}", request.Page, request.Limit);

            var documents = await query
                .Include(gd => gd.LetterTypeDefinition)
                .Include(gd => gd.GeneratedByUser)
                .Include(gd => gd.EmailJobs)
                .OrderByDescending(gd => gd.GeneratedAt)
                .Skip((request.Page - 1) * request.Limit)
                .Take(request.Limit)
                .AsNoTracking() // Improve performance for read-only queries
                .ToListAsync();

            _logger.LogInformation("📋 [DOCUMENT-REQUESTS] Retrieved {Count} documents from database", documents.Count);

            var documentRequests = documents.Select(gd => new DocumentRequestDto
            {
                Id = gd.Id.ToString(),
                EmployeeId = gd.ExcelUploadId?.ToString() ?? string.Empty,
                EmployeeName = gd.GeneratedByUser?.FirstName + " " + gd.GeneratedByUser?.LastName ?? "Unknown User",
                DocumentType = gd.LetterTypeDefinition?.DisplayName ?? "Unknown Document Type",
                Status = GetDocumentStatus(gd),
                RequestedBy = gd.GeneratedByUser?.FirstName + " " + gd.GeneratedByUser?.LastName ?? "Unknown User",
                CreatedAt = gd.GeneratedAt,
                ProcessedAt = gd.EmailJobs.FirstOrDefault()?.SentAt,
                Comments = gd.Metadata,
                Metadata = gd.Metadata
            }).ToList();

            _logger.LogInformation("✅ [DOCUMENT-REQUESTS] Mapped {Count} document requests", documentRequests.Count);
            return documentRequests;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [DOCUMENT-REQUESTS] Error getting document requests");
            // Return empty list instead of throwing to prevent frontend crashes
            return new List<DocumentRequestDto>();
        }
    }

    public async Task<DocumentRequestStatsDto> GetDocumentRequestStatsAsync()
    {
        try
        {
            _logger.LogInformation("Getting document request statistics");

            // Use a single query with conditional aggregation for better performance
            var stats = await _generatedDocumentRepository.GetQueryable()
                .GroupBy(gd => 1)
                .Select(g => new DocumentRequestStatsDto
                {
                    TotalRequests = g.Count(),
                    PendingRequests = g.Count(gd => gd.EmailJobs.Any(ej => ej.Status == "pending")),
                    ApprovedRequests = g.Count(gd => gd.EmailJobs.Any(ej => ej.Status == "delivered" || ej.Status == "opened")),
                    RejectedRequests = g.Count(gd => gd.EmailJobs.Any(ej => ej.Status == "bounced" || ej.Status == "dropped")),
                    InProgressRequests = g.Count(gd => gd.EmailJobs.Any(ej => ej.Status == "sent"))
                })
                .AsNoTracking()
                .FirstOrDefaultAsync();

            if (stats == null)
            {
                stats = new DocumentRequestStatsDto();
            }

            _logger.LogInformation("Document request statistics calculated successfully");
            return stats;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting document request statistics");
            throw;
        }
    }

    private async Task<List<ActivityDto>> GetRecentActivitiesAsync(string? userId = null, bool isAdmin = false, string dataScope = "ER")
    {
        try
        {
            _logger.LogDebug("📊 [RECENT-ACTIVITIES] Getting recent activities for scope: {DataScope}", dataScope);
            var activities = new List<ActivityDto>();

            // Execute queries sequentially to avoid DbContext concurrency issues
            var userGuid = !string.IsNullOrEmpty(userId) && Guid.TryParse(userId, out var parsed) ? parsed : (Guid?)null;

            var recentDocuments = await GetRecentDocumentActivitiesAsync(userGuid, isAdmin, dataScope);
            var recentEmails = await GetRecentEmailActivitiesAsync(userId, isAdmin, dataScope);

            activities.AddRange(recentDocuments);
            activities.AddRange(recentEmails);

            return activities
                .OrderByDescending(a => a.CreatedAt)
                .Take(10)
                .ToList();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting recent activities");
            return new List<ActivityDto>();
        }
    }

    private async Task<List<ActivityDto>> GetRecentDocumentActivitiesAsync(Guid? userGuid, bool isAdmin, string dataScope = "ER")
    {
        var documentsQuery = _generatedDocumentRepository.GetQueryable()
            .Include(gd => gd.GeneratedByUser)
            .AsQueryable();

        if (!isAdmin && userGuid.HasValue)
        {
            documentsQuery = documentsQuery.Where(gd => gd.GeneratedBy == userGuid.Value);
        }

        var recentDocuments = await documentsQuery
            .OrderByDescending(gd => gd.GeneratedAt)
            .Take(5)
            .AsNoTracking()
            .ToListAsync();

        return recentDocuments
            .Where(doc => doc.GeneratedByUser != null)
            .Select(doc => new ActivityDto
            {
                Id = doc.Id.ToString(),
                Type = "document_generation",
                EmployeeName = $"{doc.GeneratedByUser!.FirstName} {doc.GeneratedByUser.LastName}".Trim(),
                EmployeeId = doc.GeneratedByUser.Id.ToString(),
                Status = "completed",
                CreatedAt = doc.GeneratedAt
            })
            .ToList();
    }

    public async Task<List<ActivityDto>> GetRecentEmailActivitiesAsync(string? userId = null, bool isAdmin = false, string dataScope = "ER")
    {
        var emailsQuery = _emailJobRepository.GetQueryable().AsQueryable();

        var userGuid = !string.IsNullOrEmpty(userId) && Guid.TryParse(userId, out var parsedGuid) ? parsedGuid : (Guid?)null;

        if (!isAdmin && userGuid.HasValue)
        {
            emailsQuery = emailsQuery.Where(ej => ej.SentBy == userGuid.Value);
        }

        // Only select essential fields for dashboard
        var recentEmails = await emailsQuery
            .OrderByDescending(ej => ej.CreatedAt)
            .Take(5)
            .Select(ej => new ActivityDto
            {
                Id = ej.Id.ToString(),
                Type = "email_sent",
                EmployeeName = ej.RecipientName ?? "Unknown",
                EmployeeId = ej.RecipientEmail ?? "Unknown",
                Status = ej.Status,
                CreatedAt = ej.CreatedAt,
                ErrorMessage = ej.ErrorMessage,
                SendGridMessageId = ej.SendGridMessageId
            })
            .AsNoTracking()
            .ToListAsync();

        return recentEmails;
    }

    private string GetDocumentStatus(GeneratedDocument document)
    {
        var emailJob = document.EmailJobs.FirstOrDefault();
        if (emailJob == null)
            return "pending";

        return emailJob.Status switch
        {
            "pending" => "pending",
            "sent" => "in_progress",
            "delivered" or "opened" => "approved",
            "bounced" or "dropped" => "rejected",
            _ => "pending"
        };
    }

    private string MapDocumentStatusToEmailStatus(string documentStatus)
    {
        return documentStatus switch
        {
            "pending" => "pending",
            "in_progress" => "sent",
            "approved" => "delivered",
            "rejected" => "bounced",
            _ => "pending"
        };
    }

    private int CountFilesNewerThan(string root, TimeSpan maxAge)
    {
        try
        {
            if (!Directory.Exists(root)) return 0;
            var cutoff = DateTime.UtcNow - maxAge;
            var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
            var count = 0;
            foreach (var file in files)
            {
                try
                {
                    var info = new FileInfo(file);
                    if (info.Exists && (info.CreationTimeUtc >= cutoff || info.LastWriteTimeUtc >= cutoff))
                    {
                        count++;
                    }
                }
                catch { /* ignore individual file errors */ }
            }
            return count;
        }
        catch
        {
            return 0;
        }
    }

    private async Task<(int TotalUsers, int ActiveUsers, int ActiveSessions, int NewJoiningsThisMonth, int RelievedThisMonth)> GetUserStatsAsync(DateTime startOfMonth)
    {
        try
        {
            _logger.LogInformation("📊 [USER-STATS] Getting user statistics");
            
            // First, let's check what data actually exists
            var totalUsersCount = await _userRepository.CountAsync();
            var activeUsersCount = await _userRepository.CountAsync(u => u.IsActive);
            var allUsers = await _userRepository.GetQueryable().Take(5).Select(u => new { u.Id, u.IsActive, u.CreatedAt, u.LastLoginAt }).ToListAsync();
            
            _logger.LogInformation("🔍 [USER-STATS] Debug - Total users in DB: {Total}, Active users: {Active}", totalUsersCount, activeUsersCount);
            _logger.LogInformation("🔍 [USER-STATS] Debug - Sample users: {Users}", string.Join(", ", allUsers.Select(u => $"Id={u.Id}, Active={u.IsActive}, Created={u.CreatedAt:yyyy-MM-dd}, LastLogin={u.LastLoginAt}")));
            
            var userStats = await _userRepository.GetQueryable()
                .GroupBy(u => 1)
                .Select(g => new
                {
                    TotalUsers = g.Count(),
                    ActiveUsers = g.Count(u => u.IsActive),
                    ActiveSessions = g.Count(u => u.LastLoginAt.HasValue && u.LastLoginAt >= DateTime.UtcNow.AddHours(-24)),
                    NewJoiningsThisMonth = g.Count(u => u.CreatedAt >= startOfMonth),
                    RelievedThisMonth = g.Count(u => !u.IsActive && u.UpdatedAt >= startOfMonth)
                })
                .FirstOrDefaultAsync();

            if (userStats == null)
            {
                _logger.LogWarning("⚠️ [USER-STATS] No user statistics found, returning zeros");
                return (0, 0, 0, 0, 0);
            }

            _logger.LogInformation("✅ [USER-STATS] Retrieved user statistics: Total={Total}, Active={Active}, Sessions={Sessions}, NewThisMonth={New}, RelievedThisMonth={Relieved}", 
                userStats.TotalUsers, userStats.ActiveUsers, userStats.ActiveSessions, userStats.NewJoiningsThisMonth, userStats.RelievedThisMonth);

            return (userStats.TotalUsers, userStats.ActiveUsers, userStats.ActiveSessions, 
                   userStats.NewJoiningsThisMonth, userStats.RelievedThisMonth);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [USER-STATS] Error getting user statistics");
            return (0, 0, 0, 0, 0);
        }
    }

    private async Task<(int TotalLetterTypes, int ActiveLetterTypes)> GetLetterTypeStatsAsync()
    {
        try
        {
            _logger.LogInformation("📊 [LETTER-TYPE-STATS] Getting letter type statistics");
            
            // Debug: Check what data exists
            var totalLetterTypes = await _letterTypeRepository.CountAsync();
            var activeLetterTypes = await _letterTypeRepository.CountAsync(lt => lt.IsActive);
            var sampleLetterTypes = await _letterTypeRepository.GetQueryable().Take(3).Select(lt => new { lt.Id, lt.DisplayName, lt.IsActive }).ToListAsync();
            
            _logger.LogInformation("🔍 [LETTER-TYPE-STATS] Debug - Total letter types: {Total}, Active: {Active}", totalLetterTypes, activeLetterTypes);
            _logger.LogInformation("🔍 [LETTER-TYPE-STATS] Debug - Sample letter types: {Types}", string.Join(", ", sampleLetterTypes.Select(lt => $"Id={lt.Id}, DisplayName={lt.DisplayName}, Active={lt.IsActive}")));
            
            // Get letter type stats directly without GroupBy
            var letterTypeStats = new { TotalLetterTypes = totalLetterTypes, ActiveLetterTypes = activeLetterTypes };

            if (letterTypeStats == null)
            {
                _logger.LogWarning("⚠️ [LETTER-TYPE-STATS] No letter type statistics found, returning zeros");
                return (0, 0);
            }

            _logger.LogInformation("✅ [LETTER-TYPE-STATS] Retrieved letter type statistics: Total={Total}, Active={Active}", 
                letterTypeStats.TotalLetterTypes, letterTypeStats.ActiveLetterTypes);

            return (letterTypeStats.TotalLetterTypes, letterTypeStats.ActiveLetterTypes);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [LETTER-TYPE-STATS] Error getting letter type statistics");
            return (0, 0);
        }
    }

    private async Task<(int TotalDocuments, int TotalEmailJobs, int PendingEmails, int ApprovedEmails)> GetDocumentEmailStatisticsAsync()
    {
        try
        {
            var cacheKey = "document_email_stats";
            var cached = await _cacheService.GetAsync<(int TotalDocuments, int TotalEmailJobs, int PendingEmails, int ApprovedEmails)?>(cacheKey);
            if (cached != null)
            {
                _logger.LogInformation("📊 [DOCUMENT-EMAIL-STATS] Retrieved from cache");
                return cached.Value;
            }

            var totalDocuments = await _generatedDocumentRepository.CountAsync();
            var totalEmailJobs = await _emailJobRepository.CountAsync();
            var pendingEmails = await _emailJobRepository.CountAsync(ej => ej.Status == "pending" || ej.Status == "sent");
            var approvedEmails = await _emailJobRepository.CountAsync(ej => ej.Status == "delivered" || ej.Status == "opened");
            
            var result = (totalDocuments, totalEmailJobs, pendingEmails, approvedEmails);
            
            // Cache for 5 minutes
            await _cacheService.SetAsync(cacheKey, result, TimeSpan.FromMinutes(5));
            _logger.LogInformation("� [DOCUMENT-EMAIL-STATS] Cached new stats for 5 minutes");
            
            return result;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting document and email statistics");
            return (0, 0, 0, 0);
        }
    }

    private async Task<decimal> CalculateSystemUptimeAsync()
    {
        try
        {
            // For a real implementation, you would track system start time
            // For now, we'll calculate based on the oldest user creation date as a proxy
            var oldestUser = await _userRepository.GetQueryable()
                .OrderBy(u => u.CreatedAt)
                .FirstOrDefaultAsync();

            if (oldestUser == null)
            {
                return 99.9m; // Default uptime if no users exist
            }

            var systemStartTime = oldestUser.CreatedAt;
            var totalUptime = DateTime.UtcNow - systemStartTime;
            var totalDays = (decimal)totalUptime.TotalDays;

            // Simulate some downtime (for demo purposes, assume 99.9% uptime)
            // In a real system, you'd track actual downtime events
            var downtimeHours = totalDays * 0.001m; // 0.1% downtime
            var uptimeHours = totalDays * 24 - downtimeHours;
            var uptimePercentage = (uptimeHours / (totalDays * 24)) * 100;

            return Math.Round(uptimePercentage, 1);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calculating system uptime");
            return 99.9m; // Default uptime on error
        }
    }

    private async Task<(int TotalUsers, int ActiveUsers, int ActiveSessions, int NewJoiningsThisMonth, int RelievedThisMonth)> GetUserStatisticsAsync(DateTime startOfMonth, string dataScope)
    {
        try
        {
            _logger.LogDebug("📊 [USER-STATS] Getting user statistics for scope: {DataScope}", dataScope);
            
            // Filter users based on data scope
            var userFilter = dataScope switch
            {
                "ER" => (Expression<Func<DocHub.Core.Entities.User, bool>>)(u => u.Department == "ER" || string.IsNullOrEmpty(u.Department)),
                "Billing" => (Expression<Func<DocHub.Core.Entities.User, bool>>)(u => u.Department == "Billing"),
                _ => (Expression<Func<DocHub.Core.Entities.User, bool>>)(u => true) // All users
            };

            // Build a single query with the scope filter to ensure server-side evaluation
            var scopedUsers = _userRepository.GetQueryable().Where(userFilter);

            var totalUsers = await scopedUsers.CountAsync();
            var activeUsers = await scopedUsers.CountAsync(u => u.IsActive);
            // NOTE: Until session tracking is fully wired, approximate active sessions by recent logins
            var activeSessions = await scopedUsers.CountAsync(u => u.LastLoginAt.HasValue && u.LastLoginAt >= DateTime.UtcNow.AddHours(-24));
            var newJoiningsThisMonth = await scopedUsers.CountAsync(u => u.CreatedAt >= startOfMonth);
            var relievedThisMonth = await scopedUsers.CountAsync(u => !u.IsActive && u.UpdatedAt >= startOfMonth);
            
            _logger.LogDebug("📊 [USER-STATS] Scope {DataScope}: Total={Total}, Active={Active}, Sessions={Sessions}, New={New}, Relieved={Relieved}", 
                dataScope, totalUsers, activeUsers, activeSessions, newJoiningsThisMonth, relievedThisMonth);
            
            return (totalUsers, activeUsers, activeSessions, newJoiningsThisMonth, relievedThisMonth);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting user statistics for scope {DataScope}", dataScope);
            return (0, 0, 0, 0, 0);
        }
    }

    private async Task<(int TotalLetterTypes, int ActiveLetterTypes)> GetLetterTypeStatisticsAsync(string dataScope)
    {
        try
        {
            _logger.LogDebug("📊 [LETTER-TYPE-STATS] Getting letter type statistics for scope: {DataScope}", dataScope);
            
            // For now, letter types are shared across departments, but we can filter by department in the future
            var totalLetterTypes = await _letterTypeRepository.CountAsync();
            var activeLetterTypes = await _letterTypeRepository.CountAsync(lt => lt.IsActive);
            
            _logger.LogDebug("📊 [LETTER-TYPE-STATS] Scope {DataScope}: Total={Total}, Active={Active}", 
                dataScope, totalLetterTypes, activeLetterTypes);
            
            return (totalLetterTypes, activeLetterTypes);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting letter type statistics for scope {DataScope}", dataScope);
            return (0, 0);
        }
    }
}
