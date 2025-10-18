using DocHub.Core.Entities;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace DocHub.Infrastructure.Repositories;

public class GeneratedDocumentRepository : Repository<GeneratedDocument>, IGeneratedDocumentRepository
{
    private readonly ILogger<GeneratedDocumentRepository> _logger;

    public GeneratedDocumentRepository(DocHubDbContext context, ILogger<GeneratedDocumentRepository> logger) : base(context)
    {
        _logger = logger;
    }

    public async Task<IEnumerable<GeneratedDocument>> GetByLetterTypeIdAsync(Guid letterTypeId)
    {
        return await _dbSet
            .Where(gd => gd.LetterTypeDefinitionId == letterTypeId)
            .ToListAsync();
    }

    public async Task<IEnumerable<GeneratedDocument>> GetByUserIdAsync(Guid userId)
    {
        return await _dbSet
            .Where(gd => gd.CreatedBy == userId)
            .ToListAsync();
    }

    public async Task<IEnumerable<GeneratedDocument>> GetByEmailJobIdAsync(Guid emailJobId)
    {
        return await _dbSet
            .Where(gd => gd.EmailJobId == emailJobId)
            .ToListAsync();
    }

    public async Task<GeneratedDocument?> GetByFileNameAsync(string fileName)
    {
        return await _dbSet
            .FirstOrDefaultAsync(gd => gd.FileName == fileName);
    }

    public async Task<IEnumerable<GeneratedDocument>> GetRecentAsync(int count)
    {
        return await _dbSet
            .OrderByDescending(gd => gd.CreatedAt)
            .Take(count)
            .ToListAsync();
    }

    public async Task<GeneratedDocument?> GetExistingLetterAsync(Guid letterTypeId, string employeeId, Guid templateId, Guid? signatureId = null)
    {
        _logger.LogInformation("🔍 [CACHE] Searching for existing letter - LetterTypeId: {LetterTypeId}, EmployeeId: {EmployeeId}, TemplateId: {TemplateId}, SignatureId: {SignatureId}", 
            letterTypeId, employeeId, templateId, signatureId);

        var query = _dbSet
            .Where(gd => gd.LetterTypeDefinitionId == letterTypeId && 
                        gd.TemplateId == templateId);

        // If signatureId is provided, match it; if null, match null signature
        if (signatureId.HasValue)
        {
            query = query.Where(gd => gd.SignatureId == signatureId);
        }
        else
        {
            query = query.Where(gd => gd.SignatureId == null);
        }

        // Check metadata for employee ID (since we don't have a direct employee field)
        // The employee ID is stored in the metadata JSON
        var documents = await query
            .Include(gd => gd.File)
            .ToListAsync();

        _logger.LogInformation("🔍 [CACHE] Found {Count} documents matching criteria", documents.Count);

        // Filter by employee ID in metadata
        var result = documents.FirstOrDefault(doc => 
        {
            if (string.IsNullOrEmpty(doc.Metadata))
            {
                _logger.LogDebug("🔍 [CACHE] Document {DocumentId} has no metadata", doc.Id);
                return false;
            }

            try
            {
                var metadata = System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, object>>(doc.Metadata);
                var hasEmployeeId = metadata != null && 
                       metadata.ContainsKey("EmployeeId") && 
                       metadata["EmployeeId"]?.ToString() == employeeId;
                
                if (hasEmployeeId)
                {
                    _logger.LogInformation("✅ [CACHE] Found matching document {DocumentId} for employee {EmployeeId}", doc.Id, employeeId);
                }
                else
                {
                    _logger.LogDebug("🔍 [CACHE] Document {DocumentId} metadata doesn't match employee {EmployeeId}. Metadata: {Metadata}", 
                        doc.Id, employeeId, doc.Metadata);
                }
                
                return hasEmployeeId;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "🔍 [CACHE] Error parsing metadata for document {DocumentId}: {Metadata}", doc.Id, doc.Metadata);
                return false;
            }
        });

        if (result == null)
        {
            _logger.LogInformation("❌ [CACHE] No existing letter found for employee {EmployeeId}", employeeId);
        }

        return result;
    }
}
