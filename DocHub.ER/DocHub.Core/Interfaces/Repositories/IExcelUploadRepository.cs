using DocHub.Core.Entities;

namespace DocHub.Core.Interfaces.Repositories;

public interface IExcelUploadRepository : IRepository<ExcelUpload>
{
    Task<ExcelUpload?> GetByIdWithLetterTypeAsync(Guid id);
    Task<ExcelUpload?> GetByLetterTypeDefinitionIdAsync(Guid letterTypeDefinitionId);
    Task<IEnumerable<ExcelUpload>> GetByUserIdAsync(Guid userId);
    Task<IEnumerable<ExcelUpload>> GetActiveUploadsAsync();
    Task<bool> HasActiveUploadAsync(Guid letterTypeDefinitionId);
}
