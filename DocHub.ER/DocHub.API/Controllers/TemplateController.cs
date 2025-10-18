using DocHub.Core.Interfaces;
using DocHub.Shared.DTOs.Emails;
using DocHub.Shared.DTOs.Common;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using System.Security.Claims;

namespace DocHub.API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class TemplateController : ControllerBase
{
    private readonly IEmailService _emailService;
    private readonly ILogger<TemplateController> _logger;

    public TemplateController(IEmailService emailService, ILogger<TemplateController> logger)
    {
        _emailService = emailService;
        _logger = logger;
    }

    [HttpGet("{tabId}")]
    public async Task<ActionResult<ApiResponse<EmailTemplateDto>>> GetEmailTemplate(string tabId)
    {
        try
        {
            _logger.LogInformation("Getting email template for tab: {TabId}", tabId);
            
            var template = await _emailService.GetEmailTemplateAsync(tabId);
            if (template == null)
            {
                return NotFound(ApiResponse<EmailTemplateDto>.ErrorResult("Email template not found"));
            }
            
            _logger.LogInformation("Successfully retrieved email template for tab: {TabId}", tabId);
            return Ok(ApiResponse<EmailTemplateDto>.SuccessResult(template));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting email template for tab: {TabId}", tabId);
            return StatusCode(500, ApiResponse<EmailTemplateDto>.ErrorResult("An error occurred while getting email template"));
        }
    }

    [HttpPost("{tabId}")]
    public async Task<ActionResult<ApiResponse<EmailTemplateDto>>> SaveEmailTemplate(string tabId, [FromBody] SaveEmailTemplateRequest request)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return BadRequest(ApiResponse<EmailTemplateDto>.ErrorResult("Invalid request data"));
            }

            _logger.LogInformation("Saving email template for tab: {TabId}", tabId);
            
            var userId = GetCurrentUserId();
            var template = await _emailService.SaveEmailTemplateAsync(tabId, request, userId);
            
            _logger.LogInformation("Successfully saved email template for tab: {TabId}", tabId);
            return Ok(ApiResponse<EmailTemplateDto>.SuccessResult(template));
        }
        catch (ArgumentException ex)
        {
            _logger.LogWarning(ex, "Invalid request for saving email template: {Message}", ex.Message);
            return BadRequest(ApiResponse<EmailTemplateDto>.ErrorResult(ex.Message));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error saving email template for tab: {TabId}", tabId);
            return StatusCode(500, ApiResponse<EmailTemplateDto>.ErrorResult("An error occurred while saving email template"));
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
