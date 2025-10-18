using DocHub.Core.Entities;

namespace DocHub.Core.Interfaces.Repositories;

public interface ILetterTypeDefinitionRepository : IRepository<LetterTypeDefinition>
{
    Task<IEnumerable<LetterTypeDefinition>> GetByDepartmentAsync(string department);
    Task<LetterTypeDefinition?> GetByTypeKeyAsync(string typeKey);
    Task<IEnumerable<LetterTypeDefinition>> GetActiveAsync();
    Task<bool> ExistsByTypeKeyAsync(string typeKey);
    Task<IEnumerable<LetterTypeDefinition>> GetWithFieldsAsync();
    Task<LetterTypeDefinition?> GetByIdWithFieldsAsync(Guid id);
}
