using DocHub.Core.Entities;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DocHub.Infrastructure.Repositories;

public class TableSchemaRepository : Repository<TableSchema>, ITableSchemaRepository
{
    public TableSchemaRepository(DocHubDbContext context) : base(context)
    {
    }

    public async Task<TableSchema?> GetByLetterTypeIdAsync(Guid letterTypeId)
    {
        return await _dbSet
            .FirstOrDefaultAsync(ts => ts.LetterTypeDefinitionId == letterTypeId);
    }

    public async Task<bool> ExistsByLetterTypeIdAsync(Guid letterTypeId)
    {
        return await _dbSet
            .AnyAsync(ts => ts.LetterTypeDefinitionId == letterTypeId);
    }

    public async Task<IEnumerable<TableSchema>> GetByTableNameAsync(string tableName)
    {
        return await _dbSet
            .Where(ts => ts.TableName == tableName)
            .ToListAsync();
    }
}