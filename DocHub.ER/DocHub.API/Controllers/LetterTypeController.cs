using DocHub.Core.Interfaces;
using DocHub.Shared.DTOs.Tabs;
using DocHub.Shared.DTOs.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace DocHub.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class LetterTypeController : ControllerBase
{
    private readonly ITabManagementService _tabService;
    private readonly ILogger<LetterTypeController> _logger;

    public LetterTypeController(ITabManagementService tabService, ILogger<LetterTypeController> logger)
    {
        _tabService = tabService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<ActionResult<ApiResponse<IEnumerable<LetterTypeDefinitionDto>>>> GetLetterTypes()
    {
        try
        {
            _logger.LogInformation("Getting all letter types");
            
            var letterTypes = await _tabService.GetLetterTypesAsync();
            
            _logger.LogInformation("Successfully retrieved {Count} letter types", letterTypes.Count());
            return Ok(ApiResponse<IEnumerable<LetterTypeDefinitionDto>>.SuccessResult(letterTypes));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting letter types");
            return StatusCode(500, ApiResponse<IEnumerable<LetterTypeDefinitionDto>>.ErrorResult("An error occurred while getting letter types"));
        }
    }

    [HttpGet("{id}")]
    public async Task<ActionResult<ApiResponse<LetterTypeDefinitionDto>>> GetLetterType(Guid id)
    {
        try
        {
            _logger.LogInformation("Getting letter type with ID: {Id}", id);
            
            var letterType = await _tabService.GetLetterTypeAsync(id);
            if (letterType == null)
            {
                return NotFound(ApiResponse<LetterTypeDefinitionDto>.ErrorResult("Letter type not found"));
            }
            
            _logger.LogInformation("Successfully retrieved letter type: {Name}", letterType.DisplayName);
            return Ok(ApiResponse<LetterTypeDefinitionDto>.SuccessResult(letterType));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting letter type with ID: {Id}", id);
            return StatusCode(500, ApiResponse<LetterTypeDefinitionDto>.ErrorResult("An error occurred while getting letter type"));
        }
    }

    [HttpPost]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<LetterTypeDefinitionDto>>> CreateLetterType([FromBody] CreateLetterTypeRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<LetterTypeDefinitionDto>.ErrorResult("Invalid request data"));
            }

            _logger.LogInformation("Creating new letter type: {Name}", request.DisplayName);
            
            var userId = GetCurrentUserId();
            var letterType = await _tabService.CreateLetterTypeAsync(request, userId);
            
            _logger.LogInformation("Successfully created letter type with ID: {Id}", letterType.Id);
            return Ok(ApiResponse<LetterTypeDefinitionDto>.SuccessResult(letterType));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid request for creating letter type: {Message}", ex.Message);
            return BadRequest(ApiResponse<LetterTypeDefinitionDto>.ErrorResult(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating letter type: {Name}", request.DisplayName);
            return StatusCode(500, ApiResponse<LetterTypeDefinitionDto>.ErrorResult("An error occurred while creating letter type"));
        }
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<LetterTypeDefinitionDto>>> UpdateLetterType(Guid id, [FromBody] UpdateLetterTypeRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<LetterTypeDefinitionDto>.ErrorResult("Invalid request data"));
            }

            _logger.LogInformation("Updating letter type with ID: {Id}", id);
            
            var userId = GetCurrentUserId();
            var letterType = await _tabService.UpdateLetterTypeAsync(id, request, userId);
            if (letterType == null)
            {
                return NotFound(ApiResponse<LetterTypeDefinitionDto>.ErrorResult("Letter type not found"));
            }
            
            _logger.LogInformation("Successfully updated letter type: {Name}", letterType.DisplayName);
            return Ok(ApiResponse<LetterTypeDefinitionDto>.SuccessResult(letterType));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid request for updating letter type: {Message}", ex.Message);
            return BadRequest(ApiResponse<LetterTypeDefinitionDto>.ErrorResult(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating letter type with ID: {Id}", id);
            return StatusCode(500, ApiResponse<LetterTypeDefinitionDto>.ErrorResult("An error occurred while updating letter type"));
        }
    }

    [HttpDelete("{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<string>>> DeleteLetterType(Guid id)
    {
        try
        {
            _logger.LogInformation("Deleting letter type with ID: {Id}", id);
            
            var userId = GetCurrentUserId();
            await _tabService.DeleteLetterTypeAsync(id, userId);
            
            _logger.LogInformation("Successfully deleted letter type with ID: {Id}", id);
            return Ok(ApiResponse<string>.SuccessResult("Letter type deleted successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting letter type with ID: {Id}", id);
            return StatusCode(500, ApiResponse<string>.ErrorResult("An error occurred while deleting letter type"));
        }
    }

    [HttpGet("{letterTypeId}/fields")]
    public async Task<ActionResult<ApiResponse<IEnumerable<DynamicFieldDto>>>> GetFields(Guid letterTypeId)
    {
        try
        {
            _logger.LogInformation("Getting fields for letter type: {LetterTypeId}", letterTypeId);
            
            var fields = await _tabService.GetFieldsAsync(letterTypeId);
            
            _logger.LogInformation("Successfully retrieved {Count} fields for letter type: {LetterTypeId}", fields.Count(), letterTypeId);
            return Ok(ApiResponse<IEnumerable<DynamicFieldDto>>.SuccessResult(fields));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting fields for letter type: {LetterTypeId}", letterTypeId);
            return StatusCode(500, ApiResponse<IEnumerable<DynamicFieldDto>>.ErrorResult("An error occurred while getting fields"));
        }
    }

    [HttpPost("{letterTypeId}/fields")]
    public async Task<ActionResult<ApiResponse<DynamicFieldDto>>> CreateField(Guid letterTypeId, [FromBody] CreateDynamicFieldRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<DynamicFieldDto>.ErrorResult("Invalid request data"));
            }

            _logger.LogInformation("Creating field for letter type: {LetterTypeId}", letterTypeId);
            
            var userId = GetCurrentUserId();
            var field = await _tabService.CreateFieldAsync(request, userId);
            
            _logger.LogInformation("Successfully created field with ID: {FieldId} for letter type: {LetterTypeId}", field.Id, letterTypeId);
            return Ok(ApiResponse<DynamicFieldDto>.SuccessResult(field));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid request for creating field: {Message}", ex.Message);
            return BadRequest(ApiResponse<DynamicFieldDto>.ErrorResult(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating field for letter type: {LetterTypeId}", letterTypeId);
            return StatusCode(500, ApiResponse<DynamicFieldDto>.ErrorResult("An error occurred while creating field"));
        }
    }

    [HttpPut("{letterTypeId}/fields/{fieldId}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<DynamicFieldDto>>> UpdateField(Guid letterTypeId, Guid fieldId, [FromBody] UpdateDynamicFieldRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<DynamicFieldDto>.ErrorResult("Invalid request data"));
            }

            _logger.LogInformation("Updating field {FieldId} for letter type: {LetterTypeId}", fieldId, letterTypeId);
            
            var userId = GetCurrentUserId();
            var field = await _tabService.UpdateFieldAsync(fieldId, request, userId);
            if (field == null)
            {
                return NotFound(ApiResponse<DynamicFieldDto>.ErrorResult("Field not found"));
            }
            
            _logger.LogInformation("Successfully updated field {FieldId} for letter type: {LetterTypeId}", fieldId, letterTypeId);
            return Ok(ApiResponse<DynamicFieldDto>.SuccessResult(field));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid request for updating field: {Message}", ex.Message);
            return BadRequest(ApiResponse<DynamicFieldDto>.ErrorResult(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating field {FieldId} for letter type: {LetterTypeId}", fieldId, letterTypeId);
            return StatusCode(500, ApiResponse<DynamicFieldDto>.ErrorResult("An error occurred while updating field"));
        }
    }

    [HttpDelete("{letterTypeId}/fields/{fieldId}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<string>>> DeleteField(Guid letterTypeId, Guid fieldId)
    {
        try
        {
            _logger.LogInformation("Deleting field {FieldId} for letter type: {LetterTypeId}", fieldId, letterTypeId);
            
            var userId = GetCurrentUserId();
            await _tabService.DeleteFieldAsync(fieldId, userId);
            
            _logger.LogInformation("Successfully deleted field {FieldId} for letter type: {LetterTypeId}", fieldId, letterTypeId);
            return Ok(ApiResponse<string>.SuccessResult("Field deleted successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting field {FieldId} for letter type: {LetterTypeId}", fieldId, letterTypeId);
            return StatusCode(500, ApiResponse<string>.ErrorResult("An error occurred while deleting field"));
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
