using DocHub.Core.Entities;
using System.Linq.Expressions;

namespace DocHub.Core.Interfaces.Repositories;

public interface IEmailJobRepository : IRepository<EmailJob>
{
    // Advanced query methods for EmailService
    Task<IEnumerable<EmailJob>> GetByStatusAsync(string status);
    Task<IEnumerable<EmailJob>> GetByLetterTypeDefinitionIdAsync(Guid letterTypeDefinitionId);
    Task<IEnumerable<EmailJob>> GetFailedJobsAsync();
    Task<IEnumerable<EmailJob>> GetJobsForStatusCheckAsync(DateTime cutoffTime);
    Task<IEnumerable<EmailJob>> GetWithIncludesAsync(Expression<Func<EmailJob, bool>>? predicate = null);
    Task<EmailJob?> GetByIdWithIncludesAsync(Guid id);
    Task<Dictionary<string, int>> GetEmailStatsByTabAsync(Guid letterTypeDefinitionId);
    Task<int> GetTotalEmailsByTabAsync(Guid letterTypeDefinitionId);
    Task<int> GetSentEmailsByTabAsync(Guid letterTypeDefinitionId);
    Task<int> GetPendingEmailsByTabAsync(Guid letterTypeDefinitionId);
    Task<int> GetFailedEmailsByTabAsync(Guid letterTypeDefinitionId);
}
