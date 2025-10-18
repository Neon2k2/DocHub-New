using DocHub.Core.Interfaces.Repositories;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace DocHub.API.Controllers;

[ApiController]
[Route("api/documents")]
[Authorize]
public class DocumentsController : ControllerBase
{
    private readonly IGeneratedDocumentRepository _generatedDocumentRepository;
    private readonly IFileReferenceRepository _fileReferenceRepository;
    private readonly ILogger<DocumentsController> _logger;

    public DocumentsController(
        IGeneratedDocumentRepository generatedDocumentRepository,
        IFileReferenceRepository fileReferenceRepository,
        ILogger<DocumentsController> logger)
    {
        _generatedDocumentRepository = generatedDocumentRepository;
        _fileReferenceRepository = fileReferenceRepository;
        _logger = logger;
    }

    // Returns availability status so UI can show a friendly message when file is gone
    [HttpGet("{id}/status")]
    public async Task<IActionResult> GetStatus(Guid id)
    {
        var document = await _generatedDocumentRepository.GetByIdAsync(id);
        if (document == null)
        {
            return NotFound(new { message = "Generated document not found" });
        }

        var fileRef = await _fileReferenceRepository.GetByIdAsync(document.FileId);
        if (fileRef == null)
        {
            return NotFound(new { message = "File reference not found" });
        }

        var filePath = fileRef.FilePath;
        var exists = System.IO.File.Exists(filePath);
        if (!exists)
        {
            return StatusCode(410, new { available = false, message = "Document is no longer available (expired or cleaned)", reason = "expired" });
        }

        // Optional: compute expiration (3 days) purely for UI information
        var info = new FileInfo(filePath);
        var expiresAt = info.LastWriteTimeUtc.AddDays(3);
        return Ok(new { available = true, expiresAt });
    }

    // Streams the generated document if available; returns 410 Gone if file was cleaned
    [HttpGet("{id}/download")]
    public async Task<IActionResult> Download(Guid id)
    {
        try
        {
            var document = await _generatedDocumentRepository.GetByIdAsync(id);
            if (document == null)
            {
                return NotFound(new { message = "Generated document not found" });
            }

            var fileRef = await _fileReferenceRepository.GetByIdAsync(document.FileId);
            if (fileRef == null)
            {
                return NotFound(new { message = "File reference not found" });
            }

            if (!System.IO.File.Exists(fileRef.FilePath))
            {
                _logger.LogWarning("[DOCUMENTS] File not found on disk for GeneratedDocument {DocumentId}: {Path}", id, fileRef.FilePath);
                return StatusCode(410, new { message = "Document is no longer available (expired or cleaned)" });
            }

            var fileName = string.IsNullOrWhiteSpace(document.FileName) ? System.IO.Path.GetFileName(fileRef.FilePath) : document.FileName;
            var ext = System.IO.Path.GetExtension(fileRef.FilePath).ToLowerInvariant();
            var contentType = ext switch
            {
                ".pdf" => "application/pdf",
                ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
                ".doc" => "application/msword",
                _ => "application/octet-stream"
            };

            var stream = new FileStream(fileRef.FilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
            return File(stream, contentType, fileName);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[DOCUMENTS] Error downloading GeneratedDocument {DocumentId}", id);
            return StatusCode(500, new { message = "An error occurred while downloading document" });
        }
    }
}


