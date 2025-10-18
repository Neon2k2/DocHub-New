using DocHub.Core.Entities;
using DocHub.Core.Interfaces;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Shared.DTOs.Files;
using DocHub.Shared.DTOs.Documents;
using DocHub.Shared.DTOs.Excel;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using DocHub.Infrastructure.Data;
using Syncfusion.DocIO.DLS;
using Syncfusion.DocIO;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;

namespace DocHub.Application.Services;

public class FileManagementService : IFileManagementService
{
    private readonly IFileReferenceRepository _fileRepository;
    private readonly IDocumentTemplateRepository _templateRepository;
    private readonly ISignatureRepository _signatureRepository;
    private readonly IExcelUploadRepository _excelRepository;
    private readonly IUserRepository _userRepository;
    private readonly DocHubDbContext _context;
    private readonly ILogger<FileManagementService> _logger;

    public FileManagementService(
        IFileReferenceRepository fileRepository,
        IDocumentTemplateRepository templateRepository,
        ISignatureRepository signatureRepository,
        IExcelUploadRepository excelRepository,
        IUserRepository userRepository,
        DocHubDbContext context,
        ILogger<FileManagementService> logger)
    {
        _fileRepository = fileRepository;
        _templateRepository = templateRepository;
        _signatureRepository = signatureRepository;
        _excelRepository = excelRepository;
        _userRepository = userRepository;
        _context = context;
        _logger = logger;
    }

    public async Task<FileReferenceDto> UploadFileAsync(UploadFileRequest request, string userId)
    {
        try
        {
            // Validate file
            if (!await ValidateFileAsync(request.File, request.Category))
            {
                throw new ArgumentException("Invalid file format or size");
            }

            // Generate unique file path
            var fileExtension = Path.GetExtension(request.File.FileName);
            var fileName = $"{Guid.NewGuid()}{fileExtension}";
            var filePath = Path.Combine("uploads", request.Category, fileName);

            // Create directory if it doesn't exist
            var directory = Path.GetDirectoryName(filePath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            // Save file to disk
            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await request.File.CopyToAsync(stream);
            }

            // Validate user exists, fallback to admin user if not found
            var userGuid = Guid.Parse(userId);
            var userExists = await _userRepository.AnyAsync(u => u.Id == userGuid);
            if (!userExists)
            {
                _logger.LogWarning("User {UserId} not found, using admin user as fallback", userId);
                // Get admin user as fallback
                var adminUser = await _userRepository.FirstOrDefaultAsync(u => u.Email == "admin@collabera.com");
                if (adminUser != null)
                {
                    userGuid = adminUser.Id;
                    _logger.LogInformation("Using admin user {AdminUserId} as fallback", userGuid);
                }
                else
                {
                    _logger.LogError("Admin user not found, cannot proceed with file upload");
                    throw new InvalidOperationException("No valid user found for file upload");
                }
            }

            // Create file reference
            var fileReference = new FileReference
            {
                FileName = request.File.FileName,
                FilePath = filePath,
                FileSize = request.File.Length,
                MimeType = request.File.ContentType,
                Category = request.Category,
                SubCategory = request.SubCategory,
                Description = request.Description,
                UploadedBy = userGuid,
                ExpiresAt = request.ExpiresAt,
                IsTemporary = request.IsTemporary,
                Metadata = request.Metadata,
                ParentId = request.ParentId,
                ParentType = request.ParentType
            };

            await _fileRepository.AddAsync(fileReference);
            // Repository methods handle saving automatically

            _logger.LogInformation("Uploaded file {FileName} by user {UserId}", request.File.FileName, userId);

            return MapToFileReferenceDto(fileReference);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading file {FileName}", request.File.FileName);
            throw;
        }
    }

    public async Task<Stream> DownloadFileAsync(Guid fileId)
    {
        try
        {
            var fileReference = await _fileRepository.GetByIdAsync(fileId);
            if (fileReference == null || !fileReference.IsActive)
            {
                throw new ArgumentException("File not found");
            }

            if (!File.Exists(fileReference.FilePath))
            {
                throw new FileNotFoundException("File not found on disk");
            }

            return new FileStream(fileReference.FilePath, FileMode.Open, FileAccess.Read);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error downloading file {FileId}", fileId);
            throw;
        }
    }

    public async Task DeleteFileAsync(Guid fileId, string userId)
    {
        try
        {
            var fileReference = await _fileRepository.GetByIdAsync(fileId);
            if (fileReference == null)
            {
                throw new ArgumentException("File not found");
            }

            // Soft delete by setting IsActive to false
            fileReference.IsActive = false;

            // If it's a temporary file, also delete from disk
            if (fileReference.IsTemporary && File.Exists(fileReference.FilePath))
            {
                File.Delete(fileReference.FilePath);
            }

            await _fileRepository.UpdateAsync(fileReference);
            // Repository methods handle saving automatically

            _logger.LogInformation("Deleted file {FileId} by user {UserId}", fileId, userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting file {FileId}", fileId);
            throw;
        }
    }

    public async Task<FileReferenceDto> GetFileInfoAsync(Guid fileId)
    {
        try
        {
            var fileReference = await _fileRepository.GetFirstIncludingAsync(
                f => f.Id == fileId,
                f => f.UploadedByUser
            );

            if (fileReference == null)
            {
                throw new ArgumentException("File not found");
            }

            return MapToFileReferenceDto(fileReference);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting file info {FileId}", fileId);
            throw;
        }
    }

    public async Task<IEnumerable<FileReferenceDto>> GetFilesByCategoryAsync(string category)
    {
        try
        {
            var files = await _fileRepository.GetIncludingAsync(
                f => f.Category == category && f.IsActive,
                f => f.UploadedByUser
            );

            return files.Select(MapToFileReferenceDto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting files by category {Category}", category);
            throw;
        }
    }

    public async Task<DocumentTemplateDto> UploadTemplateAsync(UploadTemplateRequest request, string userId)
    {
        try
        {
            // Upload the file first
            var fileRequest = new UploadFileRequest
            {
                File = request.File,
                Category = "template",
                SubCategory = request.Type,
                Metadata = request.Metadata
            };

            var fileReference = await UploadFileAsync(fileRequest, userId);

            // Extract placeholders from the uploaded Word document
            var fileEntity = await _fileRepository.GetByIdAsync(fileReference.Id);
            if (fileEntity == null)
            {
                throw new ArgumentException("File reference not found");
            }
            var extractedPlaceholders = await ExtractPlaceholdersFromUploadedFile(fileEntity);
            var placeholdersString = string.Join(",", extractedPlaceholders);

            // Create document template
            var template = new DocumentTemplate
            {
                Name = request.Name,
                Type = request.Type,
                Category = request.Type, // Use type as category
                TabId = request.TabId, // Associate with specific tab
                FileId = fileReference.Id,
                FileName = fileReference.FileName, // Set the actual file name
                Placeholders = placeholdersString,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _logger.LogInformation("🔍 [TEMPLATE-UPLOAD] Creating template with ID: {TemplateId}", template.Id);
            _logger.LogInformation("🔍 [TEMPLATE-UPLOAD] Template details - Name: {Name}, Type: {Type}, TabId: '{TabId}', FileId: {FileId}, Placeholders: {Placeholders}", 
                template.Name, template.Type, template.TabId ?? "NULL", template.FileId, template.Placeholders);
            
            // Use execution strategy to ensure data consistency with retry logic
            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                using var transaction = await _context.Database.BeginTransactionAsync();
                try
                {
                    await _templateRepository.AddAsync(template);
                    await _context.SaveChangesAsync(); // Save to database
                    await transaction.CommitAsync(); // Commit the transaction

                    _logger.LogInformation("✅ [TEMPLATE-UPLOAD] Template saved to database: {Name} (ID: {TemplateId}) by user {UserId}", 
                        request.Name, template.Id, userId);

                    // Verify the template was actually saved by checking the database
                    var savedTemplate = await _templateRepository.GetByIdAsync(template.Id);
                    if (savedTemplate != null)
                    {
                        _logger.LogInformation("✅ [TEMPLATE-UPLOAD] Template verification successful - found in database: {Name} (ID: {TemplateId})", 
                            savedTemplate.Name, savedTemplate.Id);
                    }
                    else
                    {
                        _logger.LogError("❌ [TEMPLATE-UPLOAD] Template verification failed - not found in database: {Name} (ID: {TemplateId})", 
                            template.Name, template.Id);
                        throw new InvalidOperationException("Template was not properly saved to database");
                    }

                    // Return the template directly instead of querying the database again
                    // This avoids potential race conditions or context issues
                    _logger.LogInformation("🔍 [TEMPLATE-UPLOAD] Returning template directly: {Name} (ID: {TemplateId})", 
                        template.Name, template.Id);
                    return MapToDocumentTemplateDto(template);
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading template {Name}", request.Name);
            throw;
        }
    }

    public async Task<IEnumerable<DocumentTemplateDto>> GetTemplatesAsync(string? tabId = null)
    {
        try
        {
            _logger.LogInformation("🔍 [GET-TEMPLATES] Fetching templates for TabId: {TabId}", tabId ?? "All");
            
            // Filter by TabId if provided
            IEnumerable<DocumentTemplate> templates;
            if (!string.IsNullOrEmpty(tabId))
            {
                _logger.LogInformation("🔍 [GET-TEMPLATES] Filtering templates by TabId: {TabId}", tabId);
                templates = await _templateRepository.GetIncludingAsync(
                    t => t.IsActive && t.TabId == tabId,
                    t => t.File
                );
            }
            else
            {
                _logger.LogInformation("🔍 [GET-TEMPLATES] No TabId filter, returning all active templates");
                templates = await _templateRepository.GetIncludingAsync(
                    t => t.IsActive,
                    t => t.File
                );
            }

            _logger.LogInformation("✅ [GET-TEMPLATES] Found {Count} templates", templates.Count());
            
            // Log detailed template info for debugging
            foreach (var template in templates)
            {
                _logger.LogInformation("📄 [TEMPLATE-DEBUG] Template: '{Name}' (ID: {Id}), TabId: '{TabId}', Type: '{Type}', Category: '{Category}'", 
                    template.Name, template.Id, template.TabId ?? "NULL", template.Type, template.Category);
            }
            
            return templates.Select(MapToDocumentTemplateDto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting templates");
            throw;
        }
    }

    public async Task<DocumentTemplateDto> GetTemplateAsync(Guid id)
    {
        try
        {
            _logger.LogInformation("🔍 [TEMPLATE-GET] Looking for template with ID: {TemplateId}", id);
            
            var template = await _templateRepository.GetFirstIncludingAsync(
                t => t.Id == id,
                t => t.File
            );

            if (template == null)
            {
                _logger.LogWarning("❌ [TEMPLATE-GET] Template not found with ID: {TemplateId}", id);
                
                // Let's check if there are any templates at all
                var allTemplates = await _templateRepository.GetAllAsync();
                _logger.LogInformation("🔍 [TEMPLATE-GET] Total templates in database: {Count}", allTemplates.Count());
                
                if (allTemplates.Any())
                {
                    var latestTemplate = allTemplates.OrderByDescending(t => t.CreatedAt).First();
                    _logger.LogInformation("🔍 [TEMPLATE-GET] Latest template ID: {LatestId}, Created: {CreatedAt}", 
                        latestTemplate.Id, latestTemplate.CreatedAt);
                }
                
                throw new ArgumentException("Template not found");
            }

            _logger.LogInformation("✅ [TEMPLATE-GET] Found template: {TemplateName} (ID: {TemplateId})", template.Name, template.Id);
            return MapToDocumentTemplateDto(template);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting template {Id}", id);
            throw;
        }
    }

    public async Task DeleteTemplateAsync(Guid id, string userId)
    {
        try
        {
            var template = await _templateRepository.GetByIdAsync(id);
            if (template == null)
            {
                throw new ArgumentException("Template not found");
            }

            // Get the associated file reference
            var fileReference = await _fileRepository.GetByIdAsync(template.FileId);
            if (fileReference != null)
            {
                // Delete the physical file from disk
                if (File.Exists(fileReference.FilePath))
                {
                    File.Delete(fileReference.FilePath);
                    _logger.LogInformation("Deleted physical file {FilePath} for template {Id}", fileReference.FilePath, id);
                }

                // Soft delete the file reference
                fileReference.IsActive = false;
                await _fileRepository.UpdateAsync(fileReference);
            }

            // Soft delete the template
            template.IsActive = false;
            template.UpdatedAt = DateTime.UtcNow;
            await _templateRepository.UpdateAsync(template);
            await _context.SaveChangesAsync(); // Save to database

            _logger.LogInformation("Deleted template {Id} by user {UserId}", id, userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting template {Id}", id);
            throw;
        }
    }

    public async Task<IEnumerable<string>> ExtractPlaceholdersAsync(Guid templateId)
    {
        try
        {
            var template = await GetTemplateAsync(templateId);
            
            // If placeholders are already stored, return them
            if (!string.IsNullOrEmpty(template.Placeholders))
            {
                return template.Placeholders.Split(',').Select(p => p.Trim()).Where(p => !string.IsNullOrEmpty(p));
            }

            // Extract placeholders from the Word document
            var templateEntity = await _templateRepository.GetByIdAsync(templateId);
            if (templateEntity == null)
            {
                throw new ArgumentException("Template not found");
            }
            return await ExtractPlaceholdersFromWordDocument(templateEntity);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error extracting placeholders for template {TemplateId}", templateId);
            throw;
        }
    }

    private async Task<IEnumerable<string>> ExtractPlaceholdersFromWordDocument(DocumentTemplate template)
    {
        try
        {
            var templateBytes = await ReadTemplateFile(template);
            var placeholders = new List<string>();

            using var templateStream = new MemoryStream(templateBytes);
            using var wordDoc = new WordDocument(templateStream, FormatType.Docx);

            _logger.LogInformation("🔍 [PLACEHOLDER-EXTRACTION] Starting placeholder extraction from Word document");

            // Extract placeholders from Rich Content Controls
            foreach (WSection section in wordDoc.Sections)
            {
                foreach (WParagraph paragraph in section.Paragraphs)
                {
                    foreach (var item in paragraph.ChildEntities)
                    {
                        if (item is InlineContentControl inlineControl)
                        {
                            var tagName = inlineControl.ContentControlProperties?.Tag;
                            if (!string.IsNullOrEmpty(tagName) && !placeholders.Contains(tagName))
                            {
                                placeholders.Add(tagName);
                                _logger.LogInformation("🔍 [PLACEHOLDER-EXTRACTION] Found InlineContentControl placeholder: {TagName}", tagName);
                            }
                        }
                        else if (item is BlockContentControl blockControl)
                        {
                            var tagName = blockControl.ContentControlProperties?.Tag;
                            if (!string.IsNullOrEmpty(tagName) && !placeholders.Contains(tagName))
                            {
                                placeholders.Add(tagName);
                                _logger.LogInformation("🔍 [PLACEHOLDER-EXTRACTION] Found BlockContentControl placeholder: {TagName}", tagName);
                            }
                        }
                    }
                }
            }

            // Also check for SDT elements using OpenXML approach
            var sdtPlaceholders = ExtractPlaceholdersFromOpenXML(templateBytes);
            foreach (var placeholder in sdtPlaceholders)
            {
                if (!placeholders.Contains(placeholder))
                {
                    placeholders.Add(placeholder);
                    _logger.LogInformation("🔍 [PLACEHOLDER-EXTRACTION] Found SDT placeholder: {Placeholder}", placeholder);
                }
            }

            _logger.LogInformation("✅ [PLACEHOLDER-EXTRACTION] Extracted {Count} placeholders: {Placeholders}", 
                placeholders.Count, string.Join(", ", placeholders));

            return placeholders;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error extracting placeholders from Word document for template {TemplateId}", template.Id);
            return new List<string>();
        }
    }

    private IEnumerable<string> ExtractPlaceholdersFromOpenXML(byte[] documentBytes)
    {
        var placeholders = new List<string>();
        
        try
        {
            using var stream = new MemoryStream(documentBytes);
            using var wordDocument = WordprocessingDocument.Open(stream, false);
            
            var sdtElements = wordDocument.MainDocumentPart?.Document?.Descendants<SdtElement>();
            if (sdtElements != null)
            {
                foreach (var sdtElement in sdtElements)
                {
                    var tag = sdtElement.SdtProperties?.GetFirstChild<Tag>()?.Val?.Value;
                    if (!string.IsNullOrEmpty(tag) && !placeholders.Contains(tag))
                    {
                        placeholders.Add(tag);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Error extracting placeholders using OpenXML approach");
        }
        
        return placeholders;
    }

    private async Task<IEnumerable<string>> ExtractPlaceholdersFromUploadedFile(FileReference fileReference)
    {
        try
        {
            var fileBytes = await File.ReadAllBytesAsync(fileReference.FilePath);
            var placeholders = new List<string>();

            using var templateStream = new MemoryStream(fileBytes);
            using var wordDoc = new WordDocument(templateStream, FormatType.Docx);

            _logger.LogInformation("🔍 [TEMPLATE-UPLOAD] Extracting placeholders from uploaded file: {FileName}", fileReference.FileName);

            // Extract placeholders from Rich Content Controls
            foreach (WSection section in wordDoc.Sections)
            {
                foreach (WParagraph paragraph in section.Paragraphs)
                {
                    foreach (var item in paragraph.ChildEntities)
                    {
                        if (item is InlineContentControl inlineControl)
                        {
                            var tagName = inlineControl.ContentControlProperties?.Tag;
                            if (!string.IsNullOrEmpty(tagName) && !placeholders.Contains(tagName))
                            {
                                placeholders.Add(tagName);
                                _logger.LogInformation("🔍 [TEMPLATE-UPLOAD] Found InlineContentControl placeholder: {TagName}", tagName);
                            }
                        }
                        else if (item is BlockContentControl blockControl)
                        {
                            var tagName = blockControl.ContentControlProperties?.Tag;
                            if (!string.IsNullOrEmpty(tagName) && !placeholders.Contains(tagName))
                            {
                                placeholders.Add(tagName);
                                _logger.LogInformation("🔍 [TEMPLATE-UPLOAD] Found BlockContentControl placeholder: {TagName}", tagName);
                            }
                        }
                    }
                }
            }

            // Also check for SDT elements using OpenXML approach
            var sdtPlaceholders = ExtractPlaceholdersFromOpenXML(fileBytes);
            foreach (var placeholder in sdtPlaceholders)
            {
                if (!placeholders.Contains(placeholder))
                {
                    placeholders.Add(placeholder);
                    _logger.LogInformation("🔍 [TEMPLATE-UPLOAD] Found SDT placeholder: {Placeholder}", placeholder);
                }
            }

            _logger.LogInformation("✅ [TEMPLATE-UPLOAD] Extracted {Count} placeholders: {Placeholders}", 
                placeholders.Count, string.Join(", ", placeholders));

            return placeholders;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error extracting placeholders from uploaded file: {FileName}", fileReference.FileName);
            return new List<string>();
        }
    }

    private async Task<byte[]> ReadTemplateFile(DocumentTemplate template)
    {
        try
        {
            // Try to read from the file path if it's available
            if (template.File != null && !string.IsNullOrEmpty(template.File.FilePath) && File.Exists(template.File.FilePath))
            {
                return await File.ReadAllBytesAsync(template.File.FilePath);
            }

            // If the file reference is not loaded, try to construct the path
            var uploadsPath = Path.Combine(Directory.GetCurrentDirectory(), "uploads", "template");
            
            // Try different file naming patterns
            var possibleFileNames = new[]
            {
                $"{template.FileId}.docx",
                $"{template.FileId}.doc",
                template.File?.FileName ?? $"{template.Name}.docx",
                template.File?.FileName ?? $"{template.Name}.doc"
            };

            foreach (var fileName in possibleFileNames)
            {
                var filePath = Path.Combine(uploadsPath, fileName);
                if (File.Exists(filePath))
                {
                    return await File.ReadAllBytesAsync(filePath);
                }
            }

            throw new FileNotFoundException($"Template file not found for template: {template.Id}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error reading template file: {TemplateId}", template.Id);
            throw;
        }
    }

    public async Task<SignatureDto> UploadSignatureAsync(UploadSignatureRequest request, string userId)
    {
        try
        {
            // Upload the file first
            var fileRequest = new UploadFileRequest
            {
                File = request.File,
                Category = "signature",
                Metadata = JsonSerializer.Serialize(new { Description = request.Description }),
                IsTemporary = true,
                ExpiresAt = DateTime.UtcNow.AddDays(7) // Auto-delete after 7 days
            };

            var fileReference = await UploadFileAsync(fileRequest, userId);

            // Create signature
            var signature = new Signature
            {
                Name = request.Name,
                Description = request.Description,
                FileId = fileReference.Id,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            // Use execution strategy to ensure data consistency with retry logic
            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync(async () =>
            {
                using var transaction = await _context.Database.BeginTransactionAsync();
                try
                {
                    await _signatureRepository.AddAsync(signature);
                    await _context.SaveChangesAsync(); // Save to database
                    await transaction.CommitAsync(); // Commit the transaction

                    _logger.LogInformation("📝 [SIGNATURE-UPLOAD] Uploaded signature {Name} by user {UserId} - will auto-delete on {ExpiryDate}", 
                        request.Name, userId, fileReference.ExpiresAt?.ToString("yyyy-MM-dd HH:mm:ss UTC"));

                    return await GetSignatureAsync(signature.Id);
                }
                catch
                {
                    await transaction.RollbackAsync();
                    throw;
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading signature {Name}", request.Name);
            throw;
        }
    }

    public async Task<IEnumerable<SignatureDto>> GetSignaturesAsync()
    {
        try
        {
            var signatures = await _signatureRepository.GetIncludingAsync(
                s => s.IsActive,
                s => s.File
            );

            return signatures.Select(MapToSignatureDto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting signatures");
            throw;
        }
    }

    public async Task<SignatureDto> GetSignatureAsync(Guid id)
    {
        try
        {
        var signature = await _signatureRepository.GetFirstIncludingAsync(
            s => s.Id == id,
            s => s.File
        );

            if (signature == null)
            {
                throw new ArgumentException("Signature not found");
            }

            return MapToSignatureDto(signature);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting signature {Id}", id);
            throw;
        }
    }

    public async Task DeleteSignatureAsync(Guid id, string userId)
    {
        try
        {
            var signature = await _signatureRepository.GetByIdAsync(id);
            if (signature == null)
            {
                throw new ArgumentException("Signature not found");
            }

            // Get the associated file reference
            var fileReference = await _fileRepository.GetByIdAsync(signature.FileId);
            if (fileReference != null)
            {
                // Delete the physical file from disk
                if (File.Exists(fileReference.FilePath))
                {
                    File.Delete(fileReference.FilePath);
                    _logger.LogInformation("Deleted physical file {FilePath} for signature {Id}", fileReference.FilePath, id);
                }

                // Soft delete the file reference
                fileReference.IsActive = false;
                await _fileRepository.UpdateAsync(fileReference);
            }

            // Soft delete the signature
            signature.IsActive = false;
            signature.UpdatedAt = DateTime.UtcNow;
            await _signatureRepository.UpdateAsync(signature);
            await _context.SaveChangesAsync(); // Save to database

            _logger.LogInformation("Deleted signature {Id} by user {UserId}", id, userId);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting signature {Id}", id);
            throw;
        }
    }

    public async Task<ExcelUploadDto> UploadExcelAsync(UploadExcelRequest request, string userId)
    {
        try
        {
            // Upload the file first
            var fileRequest = new UploadFileRequest
            {
                File = request.File,
                Category = "excel",
                Metadata = request.ProcessingOptions
            };

            var fileReference = await UploadFileAsync(fileRequest, userId);

            // Create excel upload record
            var excelUpload = new ExcelUpload
            {
                LetterTypeDefinitionId = request.LetterTypeDefinitionId,
                FileId = fileReference.Id,
                ProcessingOptions = request.ProcessingOptions,
                ProcessedBy = Guid.Parse(userId),
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            // Use a transaction to ensure data consistency
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                await _excelRepository.AddAsync(excelUpload);
                await _context.SaveChangesAsync(); // Save to database
                await transaction.CommitAsync(); // Commit the transaction

                _logger.LogInformation("Uploaded Excel file for letter type {LetterTypeId} by user {UserId}", 
                    request.LetterTypeDefinitionId, userId);

                return MapToExcelUploadDto(excelUpload);
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading Excel file");
            throw;
        }
    }

    public async Task<IEnumerable<ExcelUploadDto>> GetExcelUploadsAsync(Guid? letterTypeId = null)
    {
        try
        {
            var uploads = await _excelRepository.GetIncludingAsync(
                e => letterTypeId == null || e.LetterTypeDefinitionId == letterTypeId,
                e => e.LetterTypeDefinition,
                e => e.File,
                e => e.ProcessedByUser
            );

            return uploads.Select(MapToExcelUploadDto);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting Excel uploads");
            throw;
        }
    }

    public async Task<ExcelUploadDto> GetExcelUploadAsync(Guid id)
    {
        try
        {
        var upload = await _excelRepository.GetFirstIncludingAsync(
            e => e.Id == id,
            e => e.LetterTypeDefinition,
            e => e.File,
            e => e.ProcessedByUser
        );

            if (upload == null)
            {
                throw new ArgumentException("Excel upload not found");
            }

            return MapToExcelUploadDto(upload);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting Excel upload {Id}", id);
            throw;
        }
    }

    public async Task<byte[]> ProcessFileAsync(Guid fileId, string processingOptions)
    {
        try
        {
            var fileReference = await _fileRepository.GetByIdAsync(fileId);
            if (fileReference == null || !fileReference.IsActive)
            {
                throw new ArgumentException("File not found");
            }

            if (!File.Exists(fileReference.FilePath))
            {
                throw new FileNotFoundException("File not found on disk");
            }

            // Read file content
            var fileBytes = await File.ReadAllBytesAsync(fileReference.FilePath);

            // Apply processing based on options
            var options = JsonSerializer.Deserialize<Dictionary<string, object>>(processingOptions ?? "{}");
            
            // Add your file processing logic here based on the options
            // This could include image resizing, format conversion, etc.

            return fileBytes;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error processing file {FileId}", fileId);
            throw;
        }
    }

    public Task<bool> ValidateFileAsync(IFormFile file, string category)
    {
        try
        {
            // Check file size (max 50MB)
            if (file.Length > 50 * 1024 * 1024)
            {
                return Task.FromResult(false);
            }

            // Check file extension based on category
            var allowedExtensions = category switch
            {
                "template" => new[] { ".docx", ".doc", ".pdf" },
                "signature" => new[] { ".png", ".jpg", ".jpeg", ".gif", ".bmp" },
                "excel" => new[] { ".xlsx", ".xls", ".csv" },
                "document" => new[] { ".pdf", ".docx", ".doc" },
                "generated-document" => new[] { ".pdf", ".docx", ".doc" },
                _ => new[] { ".txt" }
            };

            var fileExtension = Path.GetExtension(file.FileName).ToLowerInvariant();
            return Task.FromResult(allowedExtensions.Contains(fileExtension));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error validating file {FileName}", file.FileName);
            return Task.FromResult(false);
        }
    }

    public async Task<string> GenerateFileHashAsync(Stream fileStream)
    {
        try
        {
            using var sha256 = System.Security.Cryptography.SHA256.Create();
            var hashBytes = await sha256.ComputeHashAsync(fileStream);
            return Convert.ToBase64String(hashBytes);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating file hash");
            throw;
        }
    }

    private FileReferenceDto MapToFileReferenceDto(FileReference fileReference)
    {
        return new FileReferenceDto
        {
            Id = fileReference.Id,
            FileName = fileReference.FileName,
            FilePath = fileReference.FilePath,
            FileSize = fileReference.FileSize,
            MimeType = fileReference.MimeType,
            Category = fileReference.Category,
            SubCategory = fileReference.SubCategory,
            UploadedBy = fileReference.UploadedBy,
            UploadedByName = fileReference.UploadedByUser?.Username ?? string.Empty,
            UploadedAt = fileReference.UploadedAt,
            ExpiresAt = fileReference.ExpiresAt,
            IsTemporary = fileReference.IsTemporary,
            IsActive = fileReference.IsActive,
            Version = fileReference.Version,
            Metadata = fileReference.Metadata,
            Placeholders = fileReference.Placeholders,
            ParentId = fileReference.ParentId,
            ParentType = fileReference.ParentType
        };
    }

    private DocumentTemplateDto MapToDocumentTemplateDto(DocumentTemplate template)
    {
        return new DocumentTemplateDto
        {
            Id = template.Id,
            Name = template.Name,
            Type = template.Type,
            TabId = template.TabId,
            FileId = template.FileId,
            FileName = template.File?.FileName ?? string.Empty,
            Placeholders = template.Placeholders,
            IsActive = template.IsActive,
            CreatedAt = template.CreatedAt,
            UpdatedAt = template.UpdatedAt
        };
    }

    private SignatureDto MapToSignatureDto(Signature signature)
    {
        return new SignatureDto
        {
            Id = signature.Id,
            Name = signature.Name,
            Description = signature.Description,
            FileId = signature.FileId,
            FileName = signature.File?.FileName ?? string.Empty,
            IsActive = signature.IsActive,
            CreatedAt = signature.CreatedAt,
            UpdatedAt = signature.UpdatedAt
        };
    }

    private ExcelUploadDto MapToExcelUploadDto(ExcelUpload upload)
    {
        return new ExcelUploadDto
        {
            Id = upload.Id,
            LetterTypeDefinitionId = upload.LetterTypeDefinitionId,
            LetterTypeName = upload.LetterTypeDefinition?.DisplayName ?? string.Empty,
            FileId = upload.FileId,
            FileName = upload.File?.FileName ?? string.Empty,
            Metadata = upload.Metadata,
            ParsedData = upload.ParsedData,
            FieldMappings = upload.FieldMappings,
            ProcessingOptions = upload.ProcessingOptions,
            Results = upload.Results,
            IsProcessed = upload.IsProcessed,
            ProcessedRows = upload.ProcessedRows,
            ProcessedBy = upload.ProcessedBy,
            ProcessedByName = upload.ProcessedByUser?.Username ?? string.Empty,
            CreatedAt = upload.CreatedAt,
            UpdatedAt = upload.UpdatedAt
        };
    }

    public async Task CleanupExpiredSignaturesAsync()
    {
        try
        {
            var now = DateTime.UtcNow;
            
            // Find signatures with expired files
            var expiredSignatures = await _signatureRepository.GetIncludingAsync(
                s => s.IsActive && s.File.ExpiresAt.HasValue && s.File.ExpiresAt.Value <= now,
                s => s.File
            );

            if (!expiredSignatures.Any())
            {
                _logger.LogDebug("🧹 [SIGNATURE-CLEANUP] No expired signatures found");
                return;
            }

            _logger.LogInformation("🧹 [SIGNATURE-CLEANUP] Found {Count} expired signatures to clean up", expiredSignatures.Count());

            foreach (var signature in expiredSignatures)
            {
                try
                {
                    // Soft delete the signature
                    signature.IsActive = false;
                    signature.UpdatedAt = DateTime.UtcNow;
                    await _signatureRepository.UpdateAsync(signature);

                    // Soft delete the associated file
                    var file = signature.File;
                    file.IsActive = false;
                    file.ExpiresAt = DateTime.UtcNow; // Mark as expired
                    await _fileRepository.UpdateAsync(file);

                    // Delete the physical file
                    if (File.Exists(file.FilePath))
                    {
                        File.Delete(file.FilePath);
                        _logger.LogInformation("🗑️ [SIGNATURE-CLEANUP] Deleted physical file: {FilePath}", file.FilePath);
                    }

                    _logger.LogInformation("✅ [SIGNATURE-CLEANUP] Cleaned up expired signature: {SignatureName} (ID: {SignatureId})", 
                        signature.Name, signature.Id);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "❌ [SIGNATURE-CLEANUP] Error cleaning up signature {SignatureId}: {SignatureName}", 
                        signature.Id, signature.Name);
                }
            }

            _logger.LogInformation("🎉 [SIGNATURE-CLEANUP] Successfully cleaned up {Count} expired signatures", expiredSignatures.Count());
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [SIGNATURE-CLEANUP] Error during signature cleanup process");
        }
    }

    public async Task CleanupOldExcelUploadsAsync(TimeSpan maxAge)
    {
        try
        {
            var cutoff = DateTime.UtcNow - maxAge;
            var root = Path.Combine("uploads", "excel");
            if (!Directory.Exists(root)) return;

            await Task.Run(() =>
            {
                var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
                foreach (var file in files)
                {
                    var info = new FileInfo(file);
                    if (info.CreationTimeUtc <= cutoff || info.LastWriteTimeUtc <= cutoff)
                    {
                        try { File.Delete(file); _logger.LogInformation("🗑️ [CLEANUP] Deleted old excel file: {Path}", file); }
                        catch (Exception ex) { _logger.LogWarning(ex, "⚠️ [CLEANUP] Failed to delete excel file: {Path}", file); }
                    }
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [CLEANUP] Error during excel uploads cleanup");
        }
    }

    public async Task CleanupOldGeneratedDocumentsAsync(TimeSpan maxAge)
    {
        try
        {
            var cutoff = DateTime.UtcNow - maxAge;
            var root = Path.Combine("uploads", "generated");
            if (!Directory.Exists(root)) return;

            await Task.Run(() =>
            {
                var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
                foreach (var file in files)
                {
                    var info = new FileInfo(file);
                    if (info.CreationTimeUtc <= cutoff || info.LastWriteTimeUtc <= cutoff)
                    {
                        try { File.Delete(file); _logger.LogInformation("🗑️ [CLEANUP] Deleted old generated file: {Path}", file); }
                        catch (Exception ex) { _logger.LogWarning(ex, "⚠️ [CLEANUP] Failed to delete generated file: {Path}", file); }
                    }
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [CLEANUP] Error during generated documents cleanup");
        }
    }

    public async Task CleanupOldDocumentFolderAsync(TimeSpan maxAge)
    {
        try
        {
            var cutoff = DateTime.UtcNow - maxAge;
            var root = Path.Combine("uploads", "document");
            if (!Directory.Exists(root)) return;

            await Task.Run(() =>
            {
                var files = Directory.GetFiles(root, "*", SearchOption.AllDirectories);
                foreach (var file in files)
                {
                    var info = new FileInfo(file);
                    if (info.CreationTimeUtc <= cutoff || info.LastWriteTimeUtc <= cutoff)
                    {
                        try { File.Delete(file); _logger.LogInformation("🗑️ [CLEANUP] Deleted old document file: {Path}", file); }
                        catch (Exception ex) { _logger.LogWarning(ex, "⚠️ [CLEANUP] Failed to delete document file: {Path}", file); }
                    }
                }
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [CLEANUP] Error during document folder cleanup");
        }
    }
}