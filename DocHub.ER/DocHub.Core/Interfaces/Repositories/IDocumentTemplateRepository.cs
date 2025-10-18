using DocHub.Core.Entities;

namespace DocHub.Core.Interfaces.Repositories;

public interface IDocumentTemplateRepository : IRepository<DocumentTemplate>
{
    Task<IEnumerable<DocumentTemplate>> GetActiveAsync();
    Task<IEnumerable<DocumentTemplate>> GetByCategoryAsync(string category);
    Task<DocumentTemplate?> GetByFileNameAsync(string fileName);
    Task<bool> ExistsByFileNameAsync(string fileName);
}
