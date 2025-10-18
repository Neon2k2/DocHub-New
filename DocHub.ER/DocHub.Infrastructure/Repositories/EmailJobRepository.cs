using DocHub.Core.Entities;
using DocHub.Core.Interfaces;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using System.Linq.Expressions;

namespace DocHub.Infrastructure.Repositories;

public class EmailJobRepository : Repository<EmailJob>, IEmailJobRepository
{
    public EmailJobRepository(DocHubDbContext context) : base(context)
    {
    }

    public async Task<IEnumerable<EmailJob>> GetByStatusAsync(string status)
    {
        return await _dbSet
            .Include(e => e.LetterTypeDefinition)
            .Include(e => e.ExcelUpload)
            .Include(e => e.Document)
            .Include(e => e.SentByUser)
            .Where(e => e.Status == status)
            .ToListAsync();
    }

    public async Task<IEnumerable<EmailJob>> GetByLetterTypeDefinitionIdAsync(Guid letterTypeDefinitionId)
    {
        return await _dbSet
            .Include(e => e.LetterTypeDefinition)
            .Include(e => e.ExcelUpload)
            .Include(e => e.Document)
            .Include(e => e.SentByUser)
            .Where(e => e.LetterTypeDefinitionId == letterTypeDefinitionId)
            .ToListAsync();
    }

    public async Task<IEnumerable<EmailJob>> GetFailedJobsAsync()
    {
        return await _dbSet
            .Include(e => e.LetterTypeDefinition)
            .Include(e => e.ExcelUpload)
            .Include(e => e.Document)
            .Include(e => e.SentByUser)
            .Where(e => e.Status == "failed" || e.Status == "bounced" || e.Status == "dropped")
            .ToListAsync();
    }

    public async Task<IEnumerable<EmailJob>> GetJobsForStatusCheckAsync(DateTime cutoffTime)
    {
        return await _dbSet
            .Include(e => e.LetterTypeDefinition)
            .Include(e => e.ExcelUpload)
            .Include(e => e.Document)
            .Include(e => e.SentByUser)
            .Where(e => (e.Status == "sent" || (e.Status == "pending" && e.SentAt.HasValue && e.SentAt.Value < cutoffTime)) && 
                       e.ProviderId != null)
            .ToListAsync();
    }

    public async Task<IEnumerable<EmailJob>> GetWithIncludesAsync(Expression<Func<EmailJob, bool>>? predicate = null)
    {
        var query = _dbSet
            .Include(e => e.LetterTypeDefinition)
            .Include(e => e.ExcelUpload)
            .Include(e => e.Document)
            .Include(e => e.SentByUser)
            .AsQueryable();

        if (predicate != null)
        {
            query = query.Where(predicate);
        }

        return await query.ToListAsync();
    }

    public async Task<EmailJob?> GetByIdWithIncludesAsync(Guid id)
    {
        return await _dbSet
            .Include(e => e.LetterTypeDefinition)
            .Include(e => e.ExcelUpload)
            .Include(e => e.Document)
            .Include(e => e.SentByUser)
            .FirstOrDefaultAsync(e => e.Id == id);
    }

    public async Task<Dictionary<string, int>> GetEmailStatsByTabAsync(Guid letterTypeDefinitionId)
    {
        var stats = new Dictionary<string, int>();

        // Total emails for this tab
        stats["total"] = await _dbSet.CountAsync(e => e.LetterTypeDefinitionId == letterTypeDefinitionId);

        // Sent/delivered emails
        stats["sent"] = await _dbSet.CountAsync(e => e.LetterTypeDefinitionId == letterTypeDefinitionId && 
                                                   (e.Status == "sent" || e.Status == "delivered"));

        // Pending emails
        stats["pending"] = await _dbSet.CountAsync(e => e.LetterTypeDefinitionId == letterTypeDefinitionId && 
                                                       e.Status != "sent" && e.Status != "delivered");

        // Failed emails
        stats["failed"] = await _dbSet.CountAsync(e => e.LetterTypeDefinitionId == letterTypeDefinitionId && 
                                                       (e.Status == "bounced" || e.Status == "dropped" || e.Status == "failed"));

        return stats;
    }

    public async Task<int> GetTotalEmailsByTabAsync(Guid letterTypeDefinitionId)
    {
        return await _dbSet.CountAsync(e => e.LetterTypeDefinitionId == letterTypeDefinitionId);
    }

    public async Task<int> GetSentEmailsByTabAsync(Guid letterTypeDefinitionId)
    {
        return await _dbSet.CountAsync(e => e.LetterTypeDefinitionId == letterTypeDefinitionId && 
                                           (e.Status == "sent" || e.Status == "delivered"));
    }

    public async Task<int> GetPendingEmailsByTabAsync(Guid letterTypeDefinitionId)
    {
        return await _dbSet.CountAsync(e => e.LetterTypeDefinitionId == letterTypeDefinitionId && 
                                           e.Status != "sent" && e.Status != "delivered");
    }

    public async Task<int> GetFailedEmailsByTabAsync(Guid letterTypeDefinitionId)
    {
        return await _dbSet.CountAsync(e => e.LetterTypeDefinitionId == letterTypeDefinitionId && 
                                           (e.Status == "bounced" || e.Status == "dropped" || e.Status == "failed"));
    }
}
