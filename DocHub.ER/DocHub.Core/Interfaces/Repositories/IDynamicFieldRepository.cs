using DocHub.Core.Entities;

namespace DocHub.Core.Interfaces.Repositories;

public interface IDynamicFieldRepository : IRepository<DynamicField>
{
    Task<IEnumerable<DynamicField>> GetByLetterTypeIdAsync(Guid letterTypeId);
    Task<IEnumerable<DynamicField>> GetActiveByLetterTypeIdAsync(Guid letterTypeId);
    Task<bool> ExistsByFieldNameAsync(Guid letterTypeId, string fieldName);
    Task<DynamicField?> GetByLetterTypeAndFieldNameAsync(Guid letterTypeId, string fieldName);
}
