using DocHub.Core.Entities;

namespace DocHub.Core.Interfaces.Repositories;

public interface IGeneratedDocumentRepository : IRepository<GeneratedDocument>
{
    Task<IEnumerable<GeneratedDocument>> GetByLetterTypeIdAsync(Guid letterTypeId);
    Task<IEnumerable<GeneratedDocument>> GetByUserIdAsync(Guid userId);
    Task<IEnumerable<GeneratedDocument>> GetByEmailJobIdAsync(Guid emailJobId);
    Task<GeneratedDocument?> GetByFileNameAsync(string fileName);
    Task<IEnumerable<GeneratedDocument>> GetRecentAsync(int count);
    Task<GeneratedDocument?> GetExistingLetterAsync(Guid letterTypeId, string employeeId, Guid templateId, Guid? signatureId = null);
}
