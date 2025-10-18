using DocHub.Core.Entities;
using DocHub.Core.Interfaces;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DocHub.Infrastructure.Repositories;

public class ExcelUploadRepository : Repository<ExcelUpload>, IExcelUploadRepository
{
    public ExcelUploadRepository(DocHubDbContext context) : base(context)
    {
    }

    public async Task<ExcelUpload?> GetByIdWithLetterTypeAsync(Guid id)
    {
        return await _dbSet
            .Include(e => e.LetterTypeDefinition)
            .FirstOrDefaultAsync(e => e.Id == id);
    }

    public async Task<ExcelUpload?> GetByLetterTypeDefinitionIdAsync(Guid letterTypeDefinitionId)
    {
        return await _dbSet
            .Include(e => e.LetterTypeDefinition)
            .Where(e => e.LetterTypeDefinitionId == letterTypeDefinitionId && e.IsActive)
            .OrderByDescending(e => e.UploadedAt)
            .FirstOrDefaultAsync();
    }

    public async Task<IEnumerable<ExcelUpload>> GetByUserIdAsync(Guid userId)
    {
        return await _dbSet
            .Include(e => e.LetterTypeDefinition)
            .Where(e => e.UploadedBy == userId)
            .OrderByDescending(e => e.UploadedAt)
            .ToListAsync();
    }

    public async Task<IEnumerable<ExcelUpload>> GetActiveUploadsAsync()
    {
        return await _dbSet
            .Include(e => e.LetterTypeDefinition)
            .Where(e => e.IsActive)
            .OrderByDescending(e => e.UploadedAt)
            .ToListAsync();
    }

    public async Task<bool> HasActiveUploadAsync(Guid letterTypeDefinitionId)
    {
        return await _dbSet
            .AnyAsync(e => e.LetterTypeDefinitionId == letterTypeDefinitionId && e.IsActive);
    }
}
