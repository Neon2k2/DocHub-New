using DocHub.Core.Entities;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DocHub.Infrastructure.Repositories;

public class LetterTypeDefinitionRepository : Repository<LetterTypeDefinition>, ILetterTypeDefinitionRepository
{
    public LetterTypeDefinitionRepository(DocHubDbContext context) : base(context)
    {
    }

    public async Task<IEnumerable<LetterTypeDefinition>> GetByDepartmentAsync(string department)
    {
        return await _dbSet
            .Where(lt => lt.Department == department)
            .ToListAsync();
    }

    public async Task<LetterTypeDefinition?> GetByTypeKeyAsync(string typeKey)
    {
        return await _dbSet
            .FirstOrDefaultAsync(lt => lt.TypeKey == typeKey);
    }

    public async Task<IEnumerable<LetterTypeDefinition>> GetActiveAsync()
    {
        return await _dbSet
            .Where(lt => lt.IsActive)
            .ToListAsync();
    }

    public async Task<bool> ExistsByTypeKeyAsync(string typeKey)
    {
        return await _dbSet
            .AnyAsync(lt => lt.TypeKey == typeKey);
    }

    public async Task<IEnumerable<LetterTypeDefinition>> GetWithFieldsAsync()
    {
        return await _dbSet
            .Include(lt => lt.DynamicFields)
            .ToListAsync();
    }

    public async Task<LetterTypeDefinition?> GetByIdWithFieldsAsync(Guid id)
    {
        return await _dbSet
            .Include(lt => lt.DynamicFields)
            .FirstOrDefaultAsync(lt => lt.Id == id);
    }
}
