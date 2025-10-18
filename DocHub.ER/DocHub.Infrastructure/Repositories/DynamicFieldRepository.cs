using DocHub.Core.Entities;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DocHub.Infrastructure.Repositories;

public class DynamicFieldRepository : Repository<DynamicField>, IDynamicFieldRepository
{
    public DynamicFieldRepository(DocHubDbContext context) : base(context)
    {
    }

    public async Task<IEnumerable<DynamicField>> GetByLetterTypeIdAsync(Guid letterTypeId)
    {
        return await _dbSet
            .Where(df => df.LetterTypeDefinitionId == letterTypeId)
            .ToListAsync();
    }

    public async Task<IEnumerable<DynamicField>> GetActiveByLetterTypeIdAsync(Guid letterTypeId)
    {
        return await _dbSet
            .Where(df => df.LetterTypeDefinitionId == letterTypeId && df.IsActive)
            .ToListAsync();
    }

    public async Task<bool> ExistsByFieldNameAsync(Guid letterTypeId, string fieldName)
    {
        return await _dbSet
            .AnyAsync(df => df.LetterTypeDefinitionId == letterTypeId && df.FieldName == fieldName);
    }

    public async Task<DynamicField?> GetByLetterTypeAndFieldNameAsync(Guid letterTypeId, string fieldName)
    {
        return await _dbSet
            .FirstOrDefaultAsync(df => df.LetterTypeDefinitionId == letterTypeId && df.FieldName == fieldName);
    }
}
