using DocHub.Core.Interfaces;
using DocHub.Shared.DTOs.Tabs;
using DocHub.Shared.DTOs.Common;
using DocHub.Shared.DTOs.Emails;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using DocHub.Core.Entities;
using DocHub.Infrastructure.Data;
using Microsoft.Extensions.Caching.Memory;
using DocHub.Application.Services;

namespace DocHub.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class TabController : ControllerBase
{
    private readonly ITabManagementService _tabService;
    private readonly IDynamicLetterGenerationService _letterGenerationService;
    private readonly ITemplateService _templateService;
    private readonly IEmailService _emailService;
    private readonly IDepartmentAccessService _departmentAccessService;
    private readonly IRealTimeService _realTimeService;
    private readonly IConfiguration _configuration;
    private readonly ILogger<TabController> _logger;
    private readonly IServiceProvider _serviceProvider;
    private readonly ICacheService _cacheService;
    private readonly IExcelProcessingService _excelProcessingService;
    private readonly IUserManagementService _userManagementService;
    private readonly IDynamicTableService _dynamicTableService;

    public TabController(
        ITabManagementService tabService, 
        IDynamicLetterGenerationService letterGenerationService, 
        ITemplateService templateService, 
        IEmailService emailService, 
        IDepartmentAccessService departmentAccessService, 
        IRealTimeService realTimeService, 
        IConfiguration configuration, 
        ILogger<TabController> logger, 
        IServiceProvider serviceProvider, 
        ICacheService cacheService, 
        IExcelProcessingService excelProcessingService, 
        IUserManagementService userManagementService, 
        IDynamicTableService dynamicTableService)
    {
        _tabService = tabService;
        _letterGenerationService = letterGenerationService;
        _templateService = templateService;
        _emailService = emailService;
        _departmentAccessService = departmentAccessService;
        _realTimeService = realTimeService;
        _configuration = configuration;
        _logger = logger;
        _serviceProvider = serviceProvider;
        _cacheService = cacheService;
        _excelProcessingService = excelProcessingService;
        _userManagementService = userManagementService;
        _dynamicTableService = dynamicTableService;
    }

    // Employee Data Management Endpoints

    [HttpPut("employee-data/{tabId}")]
    public async Task<ActionResult<ApiResponse<object>>> UpdateEmployeeData(string tabId, [FromBody] UpdateEmployeeDataRequest request)
    {
        _logger.LogInformation("🚀 [UPDATE-EMPLOYEE] Method entry - tabId: {TabId}, request: {Request}", tabId, request != null ? "not null" : "null");
        _logger.LogInformation("🚀 [UPDATE-EMPLOYEE] Route matched successfully!");
        
        // Check if request is null
        if (request == null)
        {
            _logger.LogError("❌ [UPDATE-EMPLOYEE] Request is null");
            return BadRequest(new ApiResponse<object> { Success = false, Message = "Request body is required" });
        }
        
        // Log the request details
        _logger.LogInformation("🚀 [UPDATE-EMPLOYEE] Request details - EmployeeId: {EmployeeId}, Field: {Field}, Value: {Value}", 
            request.EmployeeId, request.Field, request.Value);
        
        // Check ModelState for validation errors
        if (!ModelState.IsValid)
        {
            _logger.LogError("❌ [UPDATE-EMPLOYEE] ModelState is invalid");
            var errors = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
            _logger.LogError("❌ [UPDATE-EMPLOYEE] Validation errors: {Errors}", string.Join(", ", errors));
            return BadRequest(new ApiResponse<object> { Success = false, Message = "Invalid request data" });
        }
        
        try
        {
            // Parse the tabId as GUID
            if (!Guid.TryParse(tabId, out var tabIdGuid))
            {
                _logger.LogError("❌ [UPDATE-EMPLOYEE] Invalid tabId format: {TabId}", tabId);
                return BadRequest(new ApiResponse<object> { Success = false, Message = "Invalid tab ID format" });
            }
            
            _logger.LogInformation("Updating employee data for tab: {TabId}, employee: {EmployeeId}, field: {Field}", 
                tabId, request.EmployeeId, request.Field);

            // Get the tab
            var tab = await _tabService.GetLetterTypeAsync(tabIdGuid);
            if (tab == null)
            {
                return NotFound(new ApiResponse<object> { Success = false, Message = "Tab not found" });
            }

            // Get the table schema for this tab
            var tableSchema = await _dynamicTableService.GetTableSchemaByLetterTypeAsync(tabIdGuid);
            if (tableSchema == null)
            {
                return BadRequest(new ApiResponse<object> { Success = false, Message = "No data table found for this tab" });
            }

            // Log the table schema details
            _logger.LogInformation("Table schema found - TableName: {TableName}, ColumnDefinitions: {ColumnDefinitions}", 
                tableSchema.TableName, tableSchema.ColumnDefinitions);

            // Update the employee data in the dynamic table
            var tableName = tableSchema.TableName;
            _logger.LogInformation("Using table name: {TableName} for update", tableName);
            
            // Validate that the field exists in the table schema
            // For now, we'll skip the column validation since the table schema might not have the exact column names
            // The field validation will be done at the database level when we execute the query
            _logger.LogInformation("Skipping column validation - will validate at database level");
            
            var success = await _dynamicTableService.UpdateEmployeeDataAsync(tableName, request.EmployeeId, request.Field, request.Value ?? string.Empty);
            
            if (!success)
            {
                _logger.LogWarning("No rows were updated for EmployeeId: {EmployeeId} in table: {TableName}", 
                    request.EmployeeId, tableName);
                return NotFound(new ApiResponse<object> { Success = false, Message = "Employee not found or field does not exist" });
            }

            _logger.LogInformation("Successfully updated employee data for tab: {TabId}, employee: {EmployeeId}, field: {Field}", 
                tabId, request.EmployeeId, request.Field);

            return Ok(new ApiResponse<object> { Success = true, Message = "Employee data updated successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating employee data for tab: {TabId}, employee: {EmployeeId}, field: {Field}, value: {Value}", 
                tabId, request.EmployeeId, request.Field, request.Value);
            _logger.LogError("Exception details: {ExceptionMessage}", ex.Message);
            
            // Check if it's a SQL exception about invalid column name
            if (ex.Message.Contains("Invalid column name") || ex.Message.Contains("Column") && ex.Message.Contains("does not exist"))
            {
                return BadRequest(new ApiResponse<object> { Success = false, Message = $"Field '{request.Field}' does not exist in the table" });
            }
            
            return StatusCode(500, new ApiResponse<object> { Success = false, Message = $"Error updating employee data: {ex.Message}" });
        }
    }

    [HttpDelete("{tabId}/employee-data/{employeeId}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteEmployeeData(string tabId, string employeeId)
    {
        try
        {
            _logger.LogInformation("🗑️ [DELETE-EMPLOYEE] Deleting employee data - tabId: {TabId}, employeeId: {EmployeeId}", tabId, employeeId);

            // Get the letter type to find the table name
            var letterType = await _tabService.GetLetterTypeAsync(Guid.Parse(tabId));
            if (letterType == null)
            {
                _logger.LogWarning("❌ [DELETE-EMPLOYEE] Tab not found: {TabId}", tabId);
                return NotFound(new ApiResponse<object> { Success = false, Message = "Tab not found" });
            }

            // Get the table name from the table schema
            var tableName = await _dynamicTableService.GetTableNameForLetterTypeAsync(Guid.Parse(tabId));
            if (string.IsNullOrEmpty(tableName))
            {
                _logger.LogWarning("❌ [DELETE-EMPLOYEE] No table found for tab: {TabId}", tabId);
                return NotFound(new ApiResponse<object> { Success = false, Message = "No data table found for this tab" });
            }

            _logger.LogInformation("✅ [DELETE-EMPLOYEE] Found table name: {TableName}", tableName);
            
            var success = await _dynamicTableService.DeleteEmployeeDataAsync(tableName, employeeId);
            
            if (!success)
            {
                _logger.LogWarning("❌ [DELETE-EMPLOYEE] Employee not found or could not be deleted: {EmployeeId} in table: {TableName}", 
                    employeeId, tableName);
                return NotFound(new ApiResponse<object> { Success = false, Message = "Employee not found or could not be deleted" });
            }

            _logger.LogInformation("✅ [DELETE-EMPLOYEE] Successfully deleted employee: {EmployeeId} from tab: {TabId}", 
                employeeId, tabId);

            return Ok(new ApiResponse<object> { Success = true, Message = "Employee deleted successfully" });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [DELETE-EMPLOYEE] Error deleting employee - tabId: {TabId}, employeeId: {EmployeeId}", 
                tabId, employeeId);
            
            return StatusCode(500, new ApiResponse<object> { Success = false, Message = $"Error deleting employee: {ex.Message}" });
        }
    }

    // Tab Data Management Endpoints - Using dynamic tables

    [HttpGet("{id}/data")]
    public async Task<ActionResult<ApiResponse<object>>> GetTabData(Guid id, [FromQuery] int page = 1, [FromQuery] int pageSize = 10)
    {
        try
        {
            _logger.LogInformation("🔍 [TAB-DATA] Getting data for tab {TabId}, page {Page}, pageSize {PageSize}", id, page, pageSize);
            
            // Get the letter type to find the table name
            var letterType = await _tabService.GetLetterTypeAsync(id);
            if (letterType == null)
            {
                return NotFound(ApiResponse<object>.ErrorResult("Tab not found"));
            }

            // For now, return empty data structure since we need to implement dynamic table data retrieval
            // This matches what the frontend expects
            var result = new
            {
                Data = new List<Dictionary<string, object>>(),
                TotalCount = 0,
                Page = page,
                PageSize = pageSize,
                TotalPages = 0
            };

            _logger.LogInformation("✅ [TAB-DATA] Returning empty data structure for tab {TabId}", id);
            return Ok(ApiResponse<object>.SuccessResult(result));
        }
        catch (ArgumentException ex)
        {
            _logger.LogError(ex, "❌ [TAB-DATA] Argument exception getting data for tab {TabId}: {Message}", id, ex.Message);
            return NotFound(ApiResponse<object>.ErrorResult(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [TAB-DATA] Error getting data for tab {TabId}: {Message}", id, ex.Message);
            return StatusCode(500, ApiResponse<object>.ErrorResult("An error occurred while getting tab data"));
        }
    }

    [HttpGet("{id}/statistics")]
    public async Task<ActionResult<ApiResponse<object>>> GetTabStatistics(Guid id)
    {
        try
        {
            _logger.LogInformation("📊 [TAB-STATS] Getting statistics for tab {TabId}", id);
            
            // Get the letter type to find the table name
            var letterType = await _tabService.GetLetterTypeAsync(id);
            if (letterType == null)
            {
                return NotFound(ApiResponse<object>.ErrorResult("Tab not found"));
            }

            // For now, return empty statistics since we need to implement dynamic table data retrieval
            var result = new
            {
                TotalRecords = 0,
                LastUpdated = DateTime.UtcNow,
                DataSource = letterType.DataSourceType
            };

            _logger.LogInformation("✅ [TAB-STATS] Returning empty statistics for tab {TabId}", id);
            return Ok(ApiResponse<object>.SuccessResult(result));
        }
        catch (ArgumentException ex)
        {
            _logger.LogError(ex, "❌ [TAB-STATS] Argument exception getting statistics for tab {TabId}: {Message}", id, ex.Message);
            return NotFound(ApiResponse<object>.ErrorResult(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [TAB-STATS] Error getting statistics for tab {TabId}: {Message}", id, ex.Message);
            return StatusCode(500, ApiResponse<object>.ErrorResult("An error occurred while getting tab statistics"));
        }
    }

    // Frontend-compatible endpoints

    [HttpGet("dynamic-tabs")]
    public async Task<ActionResult<ApiResponse<IEnumerable<DynamicTabDto>>>> GetDynamicTabs()
    {
        try
        {
            var letterTypes = await _tabService.GetLetterTypesAsync();
            var dynamicTabs = letterTypes.Select(ConvertToFrontendDto);
            return Ok(ApiResponse<IEnumerable<DynamicTabDto>>.SuccessResult(dynamicTabs));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting dynamic tabs");
            return StatusCode(500, ApiResponse<IEnumerable<DynamicTabDto>>.ErrorResult("An error occurred while getting dynamic tabs"));
        }
    }

    [HttpPost("dynamic-tabs")]
    public async Task<ActionResult<ApiResponse<DynamicTabDto>>> CreateDynamicTab([FromBody] CreateDynamicTabRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<DynamicTabDto>.ErrorResult("Invalid request data"));
            }

            // Convert frontend request to backend request
            var backendRequest = new CreateLetterTypeRequest
            {
                TypeKey = request.Name.Replace(" ", "_").ToLower(),
                DisplayName = request.DisplayName,
                Description = request.Description,
                DataSourceType = "Excel", // Always Excel now
                // ModuleId removed - no module dependency
                Fields = request.Fields.Select(f => new CreateDynamicFieldRequest
                {
                    FieldKey = f.Name.Replace(" ", "_").ToLower(),
                    FieldName = f.Name,
                    DisplayName = f.DisplayName,
                    FieldType = f.Type,
                    IsRequired = f.Required,
                    OrderIndex = f.Order,
                    ValidationRules = f.Validation != null ? JsonSerializer.Serialize(f.Validation) : null
                }).ToList()
            };

            var userId = GetCurrentUserId();
            var letterType = await _tabService.CreateLetterTypeAsync(backendRequest, userId);
            var dynamicTab = ConvertToFrontendDto(letterType);
            
            return Ok(ApiResponse<DynamicTabDto>.SuccessResult(dynamicTab));
        }
        catch (ArgumentException ex)
        {
            return BadRequest(ApiResponse<DynamicTabDto>.ErrorResult(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating dynamic tab");
            return StatusCode(500, ApiResponse<DynamicTabDto>.ErrorResult("An error occurred while creating dynamic tab"));
        }
    }

    [HttpGet("dynamic-tabs/{id}")]
    public async Task<ActionResult<ApiResponse<DynamicTabDto>>> GetDynamicTab(string id)
    {
        try
        {
            if (!Guid.TryParse(id, out var tabId))
            {
                return BadRequest(ApiResponse<DynamicTabDto>.ErrorResult("Invalid tab ID"));
            }

            var letterType = await _tabService.GetLetterTypeAsync(tabId);
            var dynamicTab = ConvertToFrontendDto(letterType);
            return Ok(ApiResponse<DynamicTabDto>.SuccessResult(dynamicTab));
        }
        catch (ArgumentException ex)
        {
            return NotFound(ApiResponse<DynamicTabDto>.ErrorResult(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting dynamic tab {Id}", id);
            return StatusCode(500, ApiResponse<DynamicTabDto>.ErrorResult("An error occurred while getting dynamic tab"));
        }
    }

    [HttpPut("dynamic-tabs/{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<DynamicTabDto>>> UpdateDynamicTab(string id, [FromBody] UpdateDynamicTabRequest request)
    {
        try
        {
            if (!Guid.TryParse(id, out var tabId))
            {
                return BadRequest(ApiResponse<DynamicTabDto>.ErrorResult("Invalid tab ID"));
            }

            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<DynamicTabDto>.ErrorResult("Invalid request data"));
            }

            // Convert frontend request to backend request
            var backendRequest = new UpdateLetterTypeRequest
            {
                DisplayName = request.DisplayName,
                Description = request.Description,
                IsActive = request.IsActive
            };

            var userId = GetCurrentUserId();
            var letterType = await _tabService.UpdateLetterTypeAsync(tabId, backendRequest, userId);
            var dynamicTab = ConvertToFrontendDto(letterType);
            
            return Ok(ApiResponse<DynamicTabDto>.SuccessResult(dynamicTab));
        }
        catch (ArgumentException ex)
        {
            return NotFound(ApiResponse<DynamicTabDto>.ErrorResult(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating dynamic tab {Id}", id);
            return StatusCode(500, ApiResponse<DynamicTabDto>.ErrorResult("An error occurred while updating dynamic tab"));
        }
    }

    [HttpDelete("dynamic-tabs/{id}")]
    [Authorize(Roles = "Admin")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteDynamicTab(string id)
    {
        try
        {
            if (!Guid.TryParse(id, out var tabId))
            {
                return BadRequest(ApiResponse<object>.ErrorResult("Invalid tab ID"));
            }

            var userId = GetCurrentUserId();
            await _tabService.DeleteLetterTypeAsync(tabId, userId);
            return Ok(ApiResponse<object>.SuccessResult(new { }, "Dynamic tab deleted successfully"));
        }
        catch (ArgumentException ex)
        {
            return NotFound(ApiResponse<object>.ErrorResult(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting dynamic tab {Id}", id);
            return StatusCode(500, ApiResponse<object>.ErrorResult("An error occurred while deleting dynamic tab"));
        }
    }

    // Utility Methods

    private string GetCurrentUserId()
    {
        return User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? 
               User.FindFirst("sub")?.Value ?? 
               User.FindFirst("nameid")?.Value ?? 
               throw new UnauthorizedAccessException("User ID not found in token");
    }

    private static DynamicTabDto ConvertToFrontendDto(LetterTypeDefinitionDto letterType)
    {
        return new DynamicTabDto
        {
            Id = letterType.Id.ToString(),
            Name = letterType.TypeKey,
            DisplayName = letterType.DisplayName,
            Description = letterType.Description ?? string.Empty,
            IsActive = letterType.IsActive,
            CreatedAt = letterType.CreatedAt,
            DataSource = letterType.DataSourceType.ToLower(),
            HasData = false, // This would need to be calculated
            RecordCount = 0, // This would need to be calculated
            Fields = letterType.Fields.Select(f => new DynamicTabFieldDto
            {
                Id = f.Id.ToString(),
                Name = f.FieldKey,
                DisplayName = f.DisplayName,
                Type = f.FieldType.ToLower(),
                Required = f.IsRequired,
                Placeholder = f.DefaultValue ?? string.Empty,
                Order = f.OrderIndex,
                Validation = !string.IsNullOrEmpty(f.ValidationRules) ? JsonSerializer.Deserialize<object>(f.ValidationRules) : null
            }).ToList()
        };
    }
}