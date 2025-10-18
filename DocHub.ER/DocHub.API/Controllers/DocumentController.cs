using DocHub.Core.Interfaces;
using DocHub.Core.Entities;
using DocHub.Shared.DTOs.Common;
using DocHub.Shared.DTOs.Emails;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace DocHub.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class DocumentController : ControllerBase
{
    private readonly IDynamicLetterGenerationService _letterGenerationService;
    private readonly ILogger<DocumentController> _logger;

    public DocumentController(IDynamicLetterGenerationService letterGenerationService, ILogger<DocumentController> logger)
    {
        _letterGenerationService = letterGenerationService;
        _logger = logger;
    }

    private static DocumentTemplate MapToEntity(DocumentTemplateDto dto)
    {
        if (!Guid.TryParse(dto.Id, out var templateId))
        {
            throw new ArgumentException($"Invalid template ID format: {dto.Id}");
        }
        
        if (!Guid.TryParse(dto.FileId, out var fileId))
        {
            throw new ArgumentException($"Invalid file ID format: {dto.FileId}");
        }

        return new DocumentTemplate
        {
            Id = templateId,
            Name = dto.Name,
            Type = dto.Type,
            Category = dto.Category,
            FileId = fileId,
            FileName = dto.FileName,
            Placeholders = dto.Placeholders,
            IsActive = dto.IsActive,
            CreatedAt = dto.CreatedAt,
            UpdatedAt = dto.UpdatedAt
        };
    }

    [HttpPost("{tabId}/generate-letters")]
    public async Task<IActionResult> GenerateLetters(string tabId, [FromBody] DocHub.Shared.DTOs.Emails.GenerateLettersRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                _logger.LogError("❌ [GENERATE-LETTERS] Model validation failed: {ModelState}", string.Join(", ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)));
                return BadRequest("Invalid request data");
            }

            _logger.LogInformation("🔍 [GENERATE-LETTERS] Generating letters for tab: {TabId}", tabId);
            _logger.LogInformation("🔍 [GENERATE-LETTERS] Employees count: {Count}", request.Employees.Count);
            
            // Log first employee's dynamic fields for debugging
            if (request.Employees.Count > 0)
            {
                var firstEmp = request.Employees[0];
                _logger.LogInformation("🔍 [GENERATE-LETTERS] First employee: {EmployeeId}, Name: {Name}", firstEmp.EmployeeId, firstEmp.Name);
                _logger.LogInformation("🔍 [GENERATE-LETTERS] First employee DynamicFields count: {Count}", firstEmp.DynamicFields?.Count ?? 0);
                if (firstEmp.DynamicFields != null && firstEmp.DynamicFields.Any())
                {
                    _logger.LogInformation("🔍 [GENERATE-LETTERS] First employee DynamicFields keys: {Keys}", string.Join(", ", firstEmp.DynamicFields.Keys));
                    _logger.LogInformation("🔍 [GENERATE-LETTERS] First employee DynamicFields data: {Data}", 
                        System.Text.Json.JsonSerializer.Serialize(firstEmp.DynamicFields, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
                }
                else
                {
                    _logger.LogWarning("⚠️ [GENERATE-LETTERS] First employee DynamicFields is EMPTY or NULL!");
                }
            }
            
            // Map request.Employees and request.Templates to employees list
            var employees = new List<(EmployeeDto employee, DocumentTemplate template)>();
            for (int i = 0; i < request.Employees.Count; i++)
            {
                var employee = request.Employees[i];
                var templateDto = request.Templates.Count > i ? request.Templates[i] : request.Templates.FirstOrDefault();
                if (templateDto != null)
                {
                    var template = MapToEntity(templateDto);
                    employees.Add((employee, template));
                }
            }
            
            var signaturePath = request.SignaturePath;
            var tabDto = request.TabDto;
            
            _logger.LogInformation("🔍 [GENERATE-LETTERS] Calling GenerateLetterZipAsync with {Count} employees", employees.Count);
            var zipBytes = await _letterGenerationService.GenerateLetterZipAsync(tabDto, employees, signaturePath);
            
            if (zipBytes == null || zipBytes.Length == 0)
            {
                _logger.LogWarning("❌ [GENERATE-LETTERS] Failed to generate ZIP file");
                return BadRequest("Failed to generate letters");
            }
            
            _logger.LogInformation("✅ [GENERATE-LETTERS] Successfully generated ZIP file with {Size} bytes for tab: {TabId}", zipBytes.Length, tabId);
            
            // Return the ZIP file directly as binary
            return File(zipBytes, "application/zip", $"generated-letters-{DateTime.Now:yyyy-MM-dd}.zip");
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "❌ [GENERATE-LETTERS] Invalid request for generating letters: {Message}", ex.Message);
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [GENERATE-LETTERS] Error generating letters for tab: {TabId}", tabId);
            return StatusCode(500, "An error occurred while generating letters. Please check the logs.");
        }
    }

    [HttpPost("{tabId}/generate-preview")]
    public async Task<IActionResult> GeneratePreview(string tabId, [FromBody] DocHub.Shared.DTOs.Emails.GeneratePreviewRequest request)
    {
        try
        {
            _logger.LogInformation("🔍 [GENERATE-PREVIEW] Received request for tab: {TabId}", tabId);
            _logger.LogInformation("🔍 [GENERATE-PREVIEW] Request data: {RequestData}", System.Text.Json.JsonSerializer.Serialize(request, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            
            if (!ModelState.IsValid)
            {
                _logger.LogError("❌ [GENERATE-PREVIEW] Model validation failed: {ModelState}", string.Join(", ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)));
                return BadRequest("Invalid request data");
            }

            _logger.LogInformation("Generating preview for tab: {TabId}", tabId);
            var tabDto = request.TabDto;
            var employee = request.Employee;
            var template = MapToEntity(request.Template);
            var signaturePath = request.SignaturePath;
            var employeeData = request.EmployeeData;
            var result = await _letterGenerationService.GeneratePdfPreviewAsync(tabDto, employee, template, signaturePath, employeeData);
            if (result == null)
            {
                _logger.LogWarning("Failed to generate preview for tab: {TabId}", tabId);
                return BadRequest("Failed to generate preview");
            }
            
            _logger.LogInformation("Successfully generated preview for tab: {TabId}", tabId);
            return File(result, "application/pdf", $"preview_{employee.Id}_{DateTime.Now:yyyy-MM-dd_HH-mm-ss}.pdf");
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid request for generating preview: {Message}", ex.Message);
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error generating preview for tab: {TabId}", tabId);
            return StatusCode(500, "An error occurred while generating preview");
        }
    }

    [HttpPost("{tabId}/generate-single-letter")]
    public async Task<IActionResult> GenerateSingleLetter(string tabId, [FromBody] DocHub.Shared.DTOs.Emails.GeneratePreviewRequest request)
    {
        try
        {
            _logger.LogInformation("🔍 [GENERATE-SINGLE] Received request for tab: {TabId}, employee: {EmployeeId}", tabId, request.Employee.EmployeeId);
            
            if (!ModelState.IsValid)
            {
                _logger.LogError("❌ [GENERATE-SINGLE] Model validation failed: {ModelState}", string.Join(", ", ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage)));
                return BadRequest("Invalid request data");
            }

            var tabDto = request.TabDto;
            var employee = request.Employee;
            var template = MapToEntity(request.Template);
            var signaturePath = request.SignaturePath;
            var employeeData = request.EmployeeData ?? employee.DynamicFields;

            _logger.LogInformation("🔍 [GENERATE-SINGLE] Generating DOCX letter for employee: {EmployeeId}", employee.EmployeeId);
            
            // Generate letter WITH database storage (storeInDatabase = true)
            var letterBytes = await _letterGenerationService.GenerateLetterAsync(tabDto, employee, template, signaturePath, employeeData, storeInDatabase: true);
            
            if (letterBytes == null || letterBytes.Length == 0)
            {
                _logger.LogWarning("❌ [GENERATE-SINGLE] Failed to generate letter for employee: {EmployeeId}", employee.EmployeeId);
                return BadRequest("Failed to generate letter");
            }
            
            _logger.LogInformation("✅ [GENERATE-SINGLE] Successfully generated DOCX file with {Size} bytes for employee: {EmployeeId}", letterBytes.Length, employee.EmployeeId);
            
            // Return the DOCX file directly as binary
            var fileName = $"{employee.EmployeeId}_{tabDto.Name.Replace(" ", "_")}.docx";
            return File(letterBytes, "application/vnd.openxmlformats-officedocument.wordprocessingml.document", fileName);
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "❌ [GENERATE-SINGLE] Invalid request: {Message}", ex.Message);
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [GENERATE-SINGLE] Error generating letter for tab: {TabId}", tabId);
            return StatusCode(500, "An error occurred while generating the letter. Please check the logs.");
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
