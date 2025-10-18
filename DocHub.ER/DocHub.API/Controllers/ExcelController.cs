using DocHub.Application.Services;
using DocHub.Core.Interfaces;
using DocHub.Shared.DTOs.Excel;
using DocHub.Shared.DTOs.Files;
using DocHub.Shared.DTOs.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;
using System.Text.Json;

namespace DocHub.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class ExcelController : ControllerBase
{
    private readonly IExcelProcessingService _excelService;
    private readonly IDynamicTableService _dynamicTableService;
    private readonly ILogger<ExcelController> _logger;

    public ExcelController(IExcelProcessingService excelService, IDynamicTableService dynamicTableService, ILogger<ExcelController> logger)
    {
        _excelService = excelService;
        _dynamicTableService = dynamicTableService;
        _logger = logger;
    }

    // Frontend-compatible endpoint for Excel upload by tab
    [HttpPost("tab/{tabId}")]
    public async Task<ActionResult<ApiResponse<FrontendExcelData>>> UploadExcelForTab(string tabId, [FromForm] IFormFile file, [FromForm] string? description, [FromForm] string? metadata)
    {
        try
        {
            _logger.LogInformation("🌐 [EXCEL-CONTROLLER] Received Excel upload request for tab {TabId}", tabId);
            _logger.LogInformation("📁 [EXCEL-CONTROLLER] File details: Name={FileName}, Size={FileSize}, ContentType={ContentType}", 
                file?.FileName, file?.Length, file?.ContentType);
            _logger.LogInformation("📝 [EXCEL-CONTROLLER] Additional data: Description={Description}, Metadata={Metadata}", 
                description, metadata);

            if (file == null || file.Length == 0)
            {
                _logger.LogError("❌ [EXCEL-CONTROLLER] No file provided or file is empty");
                return BadRequest(ApiResponse<FrontendExcelData>.ErrorResult("No file provided"));
            }

            if (!Guid.TryParse(tabId, out var tabGuid))
            {
                _logger.LogError("❌ [EXCEL-CONTROLLER] Invalid tab ID format: {TabId}", tabId);
                return BadRequest(ApiResponse<FrontendExcelData>.ErrorResult("Invalid tab ID format"));
            }

            // Convert IFormFile to UploadExcelRequest
            var uploadRequest = new UploadExcelRequest
            {
                File = file,
                Description = description ?? string.Empty,
                LetterTypeDefinitionId = tabGuid,
                Metadata = metadata ?? string.Empty
            };

            _logger.LogInformation("🔄 [EXCEL-CONTROLLER] Calling ExcelService.UploadExcelAsync...");
            var upload = await _excelService.UploadExcelAsync(uploadRequest, GetCurrentUserId());
            _logger.LogInformation("✅ [EXCEL-CONTROLLER] ExcelService.UploadExcelAsync completed successfully");
            _logger.LogInformation("🔍 [EXCEL-CONTROLLER] Upload DTO ID: {Id}", upload.Id);
            _logger.LogInformation("🔍 [EXCEL-CONTROLLER] Upload DTO ID is empty: {IsEmpty}", upload.Id == Guid.Empty);
            _logger.LogInformation("🔍 [EXCEL-CONTROLLER] Upload DTO FileName: {FileName}", upload.FileName);
            _logger.LogInformation("🔍 [EXCEL-CONTROLLER] Upload DTO CreatedAt: {CreatedAt}", upload.CreatedAt);

            // Convert to frontend-compatible format
            var frontendData = ConvertToFrontendExcelData(upload);
            _logger.LogInformation("✅ [EXCEL-CONTROLLER] Successfully converted to frontend format");
            _logger.LogInformation("🔍 [EXCEL-CONTROLLER] Frontend data ID: {Id}", frontendData.Id);
            _logger.LogInformation("🔍 [EXCEL-CONTROLLER] Frontend data FileName: {FileName}", frontendData.FileName);
            _logger.LogInformation("🔍 [EXCEL-CONTROLLER] Frontend data Headers count: {Count}", frontendData.Headers.Count);

            var response = ApiResponse<FrontendExcelData>.SuccessResult(frontendData);
            _logger.LogInformation("🔍 [EXCEL-CONTROLLER] Final response data ID: {Id}", response.Data?.Id);
            _logger.LogInformation("🔍 [EXCEL-CONTROLLER] Final response data: {Data}", JsonSerializer.Serialize(response.Data));
            
            return Ok(response);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [EXCEL-CONTROLLER] Error uploading Excel file for tab {TabId}", tabId);
            return StatusCode(500, ApiResponse<FrontendExcelData>.ErrorResult("An error occurred while uploading Excel file"));
        }
    }

    [HttpGet("tab/{tabId}")]
    public async Task<ActionResult<ApiResponse<FrontendExcelData>>> GetExcelDataForTab(string tabId)
    {
        try
        {
            _logger.LogInformation("🌐 [EXCEL-CONTROLLER] Getting Excel data for tab {TabId}", tabId);
            
            if (!Guid.TryParse(tabId, out var tabGuid))
            {
                _logger.LogError("❌ [EXCEL-CONTROLLER] Invalid tab ID format: {TabId}", tabId);
                return BadRequest(ApiResponse<FrontendExcelData>.ErrorResult("Invalid tab ID format"));
            }

            _logger.LogInformation("🔍 [EXCEL-CONTROLLER] Looking for Excel uploads for tab {TabId}", tabId);
            
            // Get Excel uploads for this specific tab and get the latest one
            var uploads = await _excelService.GetExcelUploadsAsync(tabGuid);
            var tabUpload = uploads.OrderByDescending(u => u.CreatedAt).FirstOrDefault();

            if (tabUpload == null)
            {
                _logger.LogInformation("ℹ️ [EXCEL-CONTROLLER] No Excel uploads found for tab {TabId}, returning empty data", tabId);
                return Ok(ApiResponse<FrontendExcelData>.SuccessResult(new FrontendExcelData
                {
                    Id = Guid.Empty,
                    Headers = new List<string>(),
                    Data = new List<Dictionary<string, object>>(),
                    FileName = string.Empty,
                    FileSize = 0,
                    UploadedAt = DateTime.UtcNow
                }));
            }

            _logger.LogInformation("✅ [EXCEL-CONTROLLER] Found Excel upload for tab {TabId}: {UploadId}", tabId, tabUpload.Id);
            
            // If the upload is processed, get data from the dynamic table
            if (tabUpload.IsProcessed && !string.IsNullOrEmpty(tabUpload.ParsedData))
            {
                try
                {
                    var parsedData = JsonSerializer.Deserialize<Dictionary<string, object>>(tabUpload.ParsedData);
                    if (parsedData != null && parsedData.ContainsKey("TableName"))
                    {
                        var tableName = parsedData["TableName"].ToString();
                        _logger.LogInformation("🔍 [EXCEL-CONTROLLER] Getting data from dynamic table: {TableName}", tableName);
                        
                        var tableData = await _excelService.GetDataFromDynamicTableAsync(tableName!);
                        var processedFrontendData = ConvertToFrontendExcelData(tabUpload, tableData);
                        return Ok(ApiResponse<FrontendExcelData>.SuccessResult(processedFrontendData));
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "❌ [EXCEL-CONTROLLER] Error getting data from dynamic table for upload {UploadId}", tabUpload.Id);
                }
            }
            
            var frontendData = ConvertToFrontendExcelData(tabUpload);
            return Ok(ApiResponse<FrontendExcelData>.SuccessResult(frontendData));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [EXCEL-CONTROLLER] Error getting Excel data for tab {TabId}: {Message}", tabId, ex.Message);
            return StatusCode(500, ApiResponse<FrontendExcelData>.ErrorResult($"An error occurred while getting Excel data: {ex.Message}"));
        }
    }

    [HttpPost("process/{uploadId}")]
    public async Task<ActionResult<ApiResponse<object>>> ProcessExcelUpload(Guid uploadId)
    {
        try
        {
            _logger.LogInformation("🔄 [EXCEL-CONTROLLER] Processing Excel upload {UploadId}", uploadId);
            _logger.LogInformation("🔍 [EXCEL-CONTROLLER] Upload ID type: {Type}", uploadId.GetType().Name);
            _logger.LogInformation("🔍 [EXCEL-CONTROLLER] Upload ID value: {Value}", uploadId.ToString());

            var userId = GetCurrentUserId();
            var request = new ProcessExcelRequest { UploadId = uploadId };
            
            _logger.LogInformation("🔍 [EXCEL-CONTROLLER] Request UploadId: {UploadId}", request.UploadId);
            
            var result = await _excelService.ProcessExcelFileAsync(request, userId);
            
            _logger.LogInformation("✅ [EXCEL-CONTROLLER] Successfully processed Excel upload {UploadId}", uploadId);
            return Ok(ApiResponse<object>.SuccessResult("Excel data processed successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [EXCEL-CONTROLLER] Error processing Excel upload {UploadId}: {Message}", uploadId, ex.Message);
            return StatusCode(500, ApiResponse<object>.ErrorResult($"An error occurred while processing Excel data: {ex.Message}"));
        }
    }

    [HttpDelete("tab/{tabId}")]
    public async Task<ActionResult<ApiResponse<object>>> DeleteExcelDataForTab(string tabId)
    {
        try
        {
            _logger.LogInformation("🗑️ [EXCEL-CONTROLLER] Deleting Excel data for tab {TabId}", tabId);

            if (!Guid.TryParse(tabId, out var tabGuid))
            {
                _logger.LogError("❌ [EXCEL-CONTROLLER] Invalid tab ID format: {TabId}", tabId);
                return BadRequest(ApiResponse<object>.ErrorResult("Invalid tab ID format"));
            }

            // Get Excel uploads for the tab and delete them
            var uploads = await _excelService.GetExcelUploadsAsync(tabGuid);
            foreach (var upload in uploads)
            {
                await _excelService.DeleteExcelUploadAsync(upload.Id, GetCurrentUserId());
            }
            
            _logger.LogInformation("✅ [EXCEL-CONTROLLER] Successfully deleted Excel data for tab {TabId}", tabId);
            return Ok(ApiResponse<object>.SuccessResult(new { }, "Excel data deleted successfully"));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "❌ [EXCEL-CONTROLLER] Error deleting Excel data for tab {TabId}", tabId);
            return StatusCode(500, ApiResponse<object>.ErrorResult("An error occurred while deleting Excel data"));
        }
    }

    private FrontendExcelData ConvertToFrontendExcelData(ExcelUploadDto upload, List<Dictionary<string, object>>? tableData = null)
    {
        try
        {
            _logger.LogInformation("🔍 [EXCEL-CONTROLLER] Converting upload DTO to frontend data - ID: {Id}", upload.Id);
            _logger.LogInformation("🔍 [EXCEL-CONTROLLER] Upload DTO ID is empty: {IsEmpty}", upload.Id == Guid.Empty);
            
            // Try to parse the ParsedData if it exists
            if (!string.IsNullOrEmpty(upload.ParsedData))
            {
                var parsedData = JsonSerializer.Deserialize<Dictionary<string, object>>(upload.ParsedData);
                if (parsedData != null && parsedData.ContainsKey("Columns"))
                {
                    var columns = JsonSerializer.Deserialize<List<Dictionary<string, object>>>(parsedData["Columns"].ToString() ?? "[]");
                    var headers = columns?.Select(c => c["ColumnName"]?.ToString() ?? "").ToList() ?? new List<string>();
                    
                    var result = new FrontendExcelData
                    {
                        Id = upload.Id,
                        Headers = headers,
                        Data = tableData ?? new List<Dictionary<string, object>>(), // Use provided table data or empty list
                        FileName = upload.FileName,
                        FileSize = upload.FileSize,
                        UploadedAt = upload.CreatedAt
                    };
                    
                    _logger.LogInformation("🔍 [EXCEL-CONTROLLER] Created frontend data with ID: {Id}, Data count: {DataCount}", result.Id, result.Data.Count);
                    return result;
                }
            }
            
            // Fallback to empty data if no parsed data available
            var fallbackResult = new FrontendExcelData
            {
                Id = upload.Id,
                Headers = new List<string>(),
                Data = tableData ?? new List<Dictionary<string, object>>(),
                FileName = upload.FileName,
                FileSize = upload.FileSize,
                UploadedAt = upload.CreatedAt
            };
            
            _logger.LogInformation("🔍 [EXCEL-CONTROLLER] Created fallback frontend data with ID: {Id}, Data count: {DataCount}", fallbackResult.Id, fallbackResult.Data.Count);
            return fallbackResult;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error converting Excel upload to frontend data");
            var errorResult = new FrontendExcelData
            {
                Id = upload.Id,
                Headers = new List<string>(),
                Data = tableData ?? new List<Dictionary<string, object>>(),
                FileName = upload.FileName,
                FileSize = upload.FileSize,
                UploadedAt = upload.CreatedAt
            };
            
            _logger.LogInformation("🔍 [EXCEL-CONTROLLER] Created error fallback frontend data with ID: {Id}, Data count: {DataCount}", errorResult.Id, errorResult.Data.Count);
            return errorResult;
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