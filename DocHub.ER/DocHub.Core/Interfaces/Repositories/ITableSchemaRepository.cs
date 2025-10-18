using DocHub.Core.Entities;

namespace DocHub.Core.Interfaces.Repositories;

public interface ITableSchemaRepository : IRepository<TableSchema>
{
    Task<TableSchema?> GetByLetterTypeIdAsync(Guid letterTypeId);
    Task<bool> ExistsByLetterTypeIdAsync(Guid letterTypeId);
    Task<IEnumerable<TableSchema>> GetByTableNameAsync(string tableName);
}
