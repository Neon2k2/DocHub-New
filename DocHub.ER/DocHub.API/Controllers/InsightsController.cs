using Microsoft.AspNetCore.Mvc;
using DocHub.Application.Services;
using DocHub.Core.Interfaces;
using DocHub.Shared.DTOs.Common;
using Microsoft.AspNetCore.Authorization;

namespace DocHub.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class InsightsController : ControllerBase
{
    private readonly IEmailService _emailService;
    private readonly ICacheService _cacheService;
    private readonly ILogger<InsightsController> _logger;

    public InsightsController(
        IEmailService emailService, 
        ICacheService cacheService,
        ILogger<InsightsController> logger)
    {
        _emailService = emailService;
        _cacheService = cacheService;
        _logger = logger;
    }

    [HttpGet("{tabId}")]
    public async Task<IActionResult> GetInsights(
        string tabId,
        [FromQuery] string timeRange = "30d")
    {
        try
        {
            _logger.LogInformation("Getting insights for tab: {TabId}, timeRange: {TimeRange}", 
                tabId, timeRange);

            var cacheKey = $"insights:{tabId}:{timeRange}";
            
            var result = await _cacheService.GetOrSetAsync(cacheKey, async () =>
            {
                var insights = await _emailService.GetInsightsAsync(tabId, timeRange);
                return insights;
            }, TimeSpan.FromMinutes(10));

            return Ok(new ApiResponse<object>
            {
                Success = true,
                Data = result
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting insights for tab: {TabId}", tabId);
            return StatusCode(500, new ApiResponse<object>
            {
                Success = false,
                Error = new ApiError { Message = "Failed to get insights" }
            });
        }
    }

    [HttpGet("{tabId}/tab-insights")]
    public async Task<ActionResult<ApiResponse<object>>> GetTabInsights(string tabId)
    {
        try
        {
            if (!Guid.TryParse(tabId, out var tabGuid))
            {
                return BadRequest(ApiResponse<object>.ErrorResult("Invalid tab ID format"));
            }

            _logger.LogInformation("Getting tab insights for tab: {TabId}", tabId);

            var cacheKey = $"tab_insights_{tabId}";
            var cached = _cacheService.Get<object>(cacheKey);
            if (cached != null)
            {
                Response.Headers["Cache-Control"] = "public, max-age=60";
                return Ok(ApiResponse<object>.SuccessResult(cached));
            }

            // Get insights from EmailService
            var result = await _emailService.GetTabInsightsAsync(tabId);
            _cacheService.Set(cacheKey, result, TimeSpan.FromMinutes(2));
            Response.Headers["Cache-Control"] = "public, max-age=60";
            return Ok(ApiResponse<object>.SuccessResult(result));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error computing insights for tab {TabId}", tabId);
            return StatusCode(500, ApiResponse<object>.ErrorResult("Failed to compute insights"));
        }
    }

}
