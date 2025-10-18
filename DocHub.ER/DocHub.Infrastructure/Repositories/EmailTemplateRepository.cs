using DocHub.Core.Entities;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DocHub.Infrastructure.Repositories;

public class EmailTemplateRepository : Repository<EmailTemplate>, IEmailTemplateRepository
{
    public EmailTemplateRepository(DocHubDbContext context) : base(context)
    {
    }

    public async Task<EmailTemplate?> GetByTabIdAsync(string tabId)
    {
        return await _dbSet
            .FirstOrDefaultAsync(et => et.TabId == tabId);
    }

    public async Task<IEnumerable<EmailTemplate>> GetActiveTemplatesAsync()
    {
        return await _dbSet
            .Where(et => et.IsActive)
            .ToListAsync();
    }

    public async Task<IEnumerable<EmailTemplate>> GetByUserIdAsync(Guid userId)
    {
        return await _dbSet
            .Where(et => et.CreatedBy == userId)
            .ToListAsync();
    }
}
