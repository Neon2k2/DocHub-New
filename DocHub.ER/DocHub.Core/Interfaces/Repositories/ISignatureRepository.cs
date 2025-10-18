using DocHub.Core.Entities;

namespace DocHub.Core.Interfaces.Repositories;

public interface ISignatureRepository : IRepository<Signature>
{
    Task<IEnumerable<Signature>> GetByUserIdAsync(Guid userId);
    Task<IEnumerable<Signature>> GetActiveByUserIdAsync(Guid userId);
    Task<Signature?> GetByFileNameAsync(string fileName);
    Task<bool> ExistsByFileNameAsync(string fileName);
}
