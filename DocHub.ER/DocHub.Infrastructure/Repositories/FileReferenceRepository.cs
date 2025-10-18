using DocHub.Core.Entities;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DocHub.Infrastructure.Repositories;

public class FileReferenceRepository : Repository<FileReference>, IFileReferenceRepository
{
    public FileReferenceRepository(DocHubDbContext context) : base(context)
    {
    }

    public async Task<IEnumerable<FileReference>> GetByUserIdAsync(Guid userId)
    {
        return await _dbSet
            .Where(fr => fr.UserId == userId)
            .ToListAsync();
    }

    public async Task<IEnumerable<FileReference>> GetByFileTypeAsync(string fileType)
    {
        return await _dbSet
            .Where(fr => fr.FileType == fileType)
            .ToListAsync();
    }

    public async Task<FileReference?> GetByFileNameAsync(string fileName)
    {
        return await _dbSet
            .FirstOrDefaultAsync(fr => fr.FileName == fileName);
    }

    public async Task<bool> ExistsByFileNameAsync(string fileName)
    {
        return await _dbSet
            .AnyAsync(fr => fr.FileName == fileName);
    }

    public async Task<IEnumerable<FileReference>> GetByEntityIdAsync(Guid entityId, string entityType)
    {
        return await _dbSet
            .Where(fr => fr.EntityId == entityId && fr.EntityType == entityType)
            .ToListAsync();
    }
}
