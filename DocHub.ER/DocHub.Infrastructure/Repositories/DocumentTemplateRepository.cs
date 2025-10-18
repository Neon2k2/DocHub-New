using DocHub.Core.Entities;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DocHub.Infrastructure.Repositories;

public class DocumentTemplateRepository : Repository<DocumentTemplate>, IDocumentTemplateRepository
{
    public DocumentTemplateRepository(DocHubDbContext context) : base(context)
    {
    }

    public async Task<IEnumerable<DocumentTemplate>> GetActiveAsync()
    {
        return await _dbSet
            .Where(dt => dt.IsActive)
            .ToListAsync();
    }

    public async Task<IEnumerable<DocumentTemplate>> GetByCategoryAsync(string category)
    {
        return await _dbSet
            .Where(dt => dt.Category == category)
            .ToListAsync();
    }

    public async Task<DocumentTemplate?> GetByFileNameAsync(string fileName)
    {
        return await _dbSet
            .FirstOrDefaultAsync(dt => dt.FileName == fileName);
    }

    public async Task<bool> ExistsByFileNameAsync(string fileName)
    {
        return await _dbSet
            .AnyAsync(dt => dt.FileName == fileName);
    }
}
