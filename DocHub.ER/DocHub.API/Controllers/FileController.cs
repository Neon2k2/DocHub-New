using DocHub.Application.Services;
using DocHub.Core.Interfaces;
using DocHub.Shared.DTOs.Files;
using DocHub.Shared.DTOs.Documents;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace DocHub.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class FileController : ControllerBase
{
    private readonly IFileManagementService _fileService;
    private readonly ILogger<FileController> _logger;

    public FileController(IFileManagementService fileService, ILogger<FileController> logger)
    {
        _fileService = fileService;
        _logger = logger;
    }

    [HttpPost("templates")]
    public async Task<ActionResult<DocumentTemplateDto>> UploadTemplate([FromForm] UploadTemplateRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var userId = GetCurrentUserId();
            var template = await _fileService.UploadTemplateAsync(request, userId);
            return Ok(template);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading template");
            return StatusCode(500, new { message = "An error occurred while uploading template" });
        }
    }

    [HttpGet("templates")]
    public async Task<ActionResult<IEnumerable<DocumentTemplateDto>>> GetTemplates([FromQuery] string? tabId = null)
    {
        try
        {
            var templates = await _fileService.GetTemplatesAsync(tabId);
            return Ok(templates);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting templates");
            return StatusCode(500, new { message = "An error occurred while getting templates" });
        }
    }

    [HttpGet("templates/{id}")]
    public async Task<ActionResult<DocumentTemplateDto>> GetTemplate(Guid id)
    {
        try
        {
            var template = await _fileService.GetTemplateAsync(id);
            if (template == null)
            {
                return NotFound(new { message = "Template not found" });
            }
            return Ok(template);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting template {TemplateId}", id);
            return StatusCode(500, new { message = "An error occurred while getting template" });
        }
    }

    [HttpGet("templates/{id}/placeholders")]
    public async Task<ActionResult<IEnumerable<string>>> GetTemplatePlaceholders(Guid id)
    {
        try
        {
            var placeholders = await _fileService.ExtractPlaceholdersAsync(id);
            return Ok(placeholders);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error extracting placeholders from template {TemplateId}", id);
            return StatusCode(500, new { message = "An error occurred while extracting placeholders" });
        }
    }

    [HttpPost("signatures")]
    public async Task<ActionResult<SignatureDto>> UploadSignature([FromForm] UploadSignatureRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var userId = GetCurrentUserId();
            var signature = await _fileService.UploadSignatureAsync(request, userId);
            return Ok(signature);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading signature");
            return StatusCode(500, new { message = "An error occurred while uploading signature" });
        }
    }

    [HttpGet("signatures")]
    public async Task<ActionResult<IEnumerable<SignatureDto>>> GetSignatures()
    {
        try
        {
            var signatures = await _fileService.GetSignaturesAsync();
            return Ok(signatures);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting signatures");
            return StatusCode(500, new { message = "An error occurred while getting signatures" });
        }
    }

    [HttpGet("signatures/{id}")]
    public async Task<ActionResult<SignatureDto>> GetSignature(Guid id)
    {
        try
        {
            var signature = await _fileService.GetSignatureAsync(id);
            if (signature == null)
            {
                return NotFound(new { message = "Signature not found" });
            }
            return Ok(signature);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting signature {SignatureId}", id);
            return StatusCode(500, new { message = "An error occurred while getting signature" });
        }
    }

    [HttpDelete("templates/{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> DeleteTemplate(Guid id)
    {
        try
        {
            var userId = GetCurrentUserId();
            await _fileService.DeleteTemplateAsync(id, userId);
            return NoContent();
        }
        catch (ArgumentException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting template {TemplateId}", id);
            return StatusCode(500, new { message = "An error occurred while deleting template" });
        }
    }

    [HttpDelete("signatures/{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> DeleteSignature(Guid id)
    {
        try
        {
            var userId = GetCurrentUserId();
            await _fileService.DeleteSignatureAsync(id, userId);
            return NoContent();
        }
        catch (ArgumentException ex)
        {
            return NotFound(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting signature {SignatureId}", id);
            return StatusCode(500, new { message = "An error occurred while deleting signature" });
        }
    }

    [HttpPost("upload")]
    public async Task<ActionResult<FileReferenceDto>> UploadFile([FromForm] UploadFileRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ModelState);
            }

            var userId = GetCurrentUserId();
            var fileReference = await _fileService.UploadFileAsync(request, userId);
            return Ok(fileReference);
        }
        catch (ArgumentException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error uploading file");
            return StatusCode(500, new { message = "An error occurred while uploading file" });
        }
    }

    [HttpPost("cleanup/expired-signatures")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult> CleanupExpiredSignatures()
    {
        try
        {
            await _fileService.CleanupExpiredSignaturesAsync();
            return Ok(new { message = "Expired signatures cleanup completed successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error during expired signatures cleanup");
            return StatusCode(500, new { message = "An error occurred during cleanup" });
        }
    }

    private string GetCurrentUserId()
    {
        return User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? 
               User.FindFirst("sub")?.Value ?? 
               User.FindFirst("nameid")?.Value ?? 
               throw new UnauthorizedAccessException("User ID not found in token");
    }
}