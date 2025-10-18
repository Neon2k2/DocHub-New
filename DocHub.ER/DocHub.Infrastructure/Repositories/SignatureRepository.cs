using DocHub.Core.Entities;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace DocHub.Infrastructure.Repositories;

public class SignatureRepository : Repository<Signature>, ISignatureRepository
{
    public SignatureRepository(DocHubDbContext context) : base(context)
    {
    }

    public async Task<IEnumerable<Signature>> GetByUserIdAsync(Guid userId)
    {
        return await _dbSet
            .Where(s => s.UserId == userId)
            .ToListAsync();
    }

    public async Task<IEnumerable<Signature>> GetActiveByUserIdAsync(Guid userId)
    {
        return await _dbSet
            .Where(s => s.UserId == userId && s.IsActive)
            .ToListAsync();
    }

    public async Task<Signature?> GetByFileNameAsync(string fileName)
    {
        return await _dbSet
            .FirstOrDefaultAsync(s => s.FileName == fileName);
    }

    public async Task<bool> ExistsByFileNameAsync(string fileName)
    {
        return await _dbSet
            .AnyAsync(s => s.FileName == fileName);
    }
}
