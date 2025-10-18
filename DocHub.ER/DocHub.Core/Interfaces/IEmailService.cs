using DocHub.Core.Entities;
using DocHub.Shared.DTOs.Emails;
using DocHub.Shared.DTOs.Common;

namespace DocHub.Core.Interfaces;

public interface IEmailService
{
    Task<IEnumerable<EmailJobDto>> GetEmailJobsAsync(GetEmailJobsRequest request, string userId, CancellationToken cancellationToken = default);

    // Email Processing
    Task<string> RenderEmailContentAsync(string template, object data);
    Task<bool> ValidateEmailAddressAsync(string email);

    Task ProcessEmailEventAsync(string eventType, object payload);


    // Email Status Polling
    Task PollEmailStatusesAsync();

    // Email History
    Task<PaginatedResponse<EmailJobSummaryDto>> GetEmailHistoryAsync(string tabId, GetEmailHistoryRequest request);
    Task<string?> GetEmailContentAsync(Guid emailJobId);
    Task<EmailStatsDto> GetEmailStatsAsync(string tabId);

    // Insights and Analytics
    Task<object> GetInsightsAsync(string tabId, string timeRange);
    Task<object> GetTabInsightsAsync(string tabId);

    // Email Template Management
    Task<EmailTemplateDto?> GetEmailTemplateAsync(string tabId);
    Task<EmailTemplateDto> SaveEmailTemplateAsync(string tabId, SaveEmailTemplateRequest request, string userId);

    // Email Job Management
    Task<EmailJobDto> UpdateEmailJobStatusAsync(Guid emailJobId, string status, string? errorMessage = null);
    Task<EmailJobDto> CreateEmailJobAsync(EmailJob emailJob);
}
