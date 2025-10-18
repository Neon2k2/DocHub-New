using DocHub.Core.Entities;

namespace DocHub.Core.Interfaces.Repositories;

public interface IFileReferenceRepository : IRepository<FileReference>
{
    Task<IEnumerable<FileReference>> GetByUserIdAsync(Guid userId);
    Task<IEnumerable<FileReference>> GetByFileTypeAsync(string fileType);
    Task<FileReference?> GetByFileNameAsync(string fileName);
    Task<bool> ExistsByFileNameAsync(string fileName);
    Task<IEnumerable<FileReference>> GetByEntityIdAsync(Guid entityId, string entityType);
}
