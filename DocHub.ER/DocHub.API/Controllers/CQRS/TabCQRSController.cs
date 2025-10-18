using DocHub.Core.Commands.Tabs;
using DocHub.Core.Queries.Tabs;
using DocHub.Application.Services;
using DocHub.Shared.DTOs.Tabs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;

namespace DocHub.API.Controllers.CQRS;

[ApiController]
[Route("api/cqrs/tabs")]
[Authorize]
public class TabCQRSController : ControllerBase
{
    private readonly ICQRSService _cqrsService;
    private readonly ILogger<TabCQRSController> _logger;

    public TabCQRSController(ICQRSService cqrsService, ILogger<TabCQRSController> logger)
    {
        _cqrsService = cqrsService;
        _logger = logger;
    }

    [HttpGet("letter-types")]
    public async Task<IActionResult> GetLetterTypes()
    {
        try
        {
            _logger.LogInformation("Getting letter types via CQRS");
            var result = await _cqrsService.SendQueryAsync(new GetLetterTypesQuery());
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting letter types via CQRS");
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpGet("letter-types/{id}")]
    public async Task<IActionResult> GetLetterTypeById(Guid id)
    {
        try
        {
            _logger.LogInformation("Getting letter type by ID via CQRS: {Id}", id);
            var result = await _cqrsService.SendQueryAsync(new GetLetterTypeByIdQuery(id));
            
            if (result == null)
                return NotFound();
                
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting letter type by ID via CQRS: {Id}", id);
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpGet("letter-types/key/{typeKey}")]
    public async Task<IActionResult> GetLetterTypeByKey(string typeKey)
    {
        try
        {
            _logger.LogInformation("Getting letter type by key via CQRS: {TypeKey}", typeKey);
            var result = await _cqrsService.SendQueryAsync(new GetLetterTypeByKeyQuery(typeKey));
            
            if (result == null)
                return NotFound();
                
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error getting letter type by key via CQRS: {TypeKey}", typeKey);
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpPost("letter-types")]
    public async Task<IActionResult> CreateLetterType([FromBody] CreateLetterTypeCommand command)
    {
        try
        {
            _logger.LogInformation("Creating letter type via CQRS: {TypeKey}", command.TypeKey);
            var result = await _cqrsService.SendCommandAsync<LetterTypeDefinitionDto>(command);
            return CreatedAtAction(nameof(GetLetterTypeById), new { id = result.Id }, result);
        }
        catch (InvalidOperationException ex)
        {
            _logger.LogWarning(ex, "Invalid operation creating letter type: {TypeKey}", command.TypeKey);
            return BadRequest(ex.Message);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error creating letter type via CQRS: {TypeKey}", command.TypeKey);
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpPut("letter-types/{id}")]
    public async Task<IActionResult> UpdateLetterType(Guid id, [FromBody] UpdateLetterTypeCommand command)
    {
        try
        {
            _logger.LogInformation("Updating letter type via CQRS: {Id}", id);
            var commandWithId = command with { Id = id };
            var result = await _cqrsService.SendCommandAsync<LetterTypeDefinitionDto>(commandWithId);
            return Ok(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error updating letter type via CQRS: {Id}", id);
            return StatusCode(500, "Internal server error");
        }
    }

    [HttpDelete("letter-types/{id}")]
    public async Task<IActionResult> DeleteLetterType(Guid id)
    {
        try
        {
            _logger.LogInformation("Deleting letter type via CQRS: {Id}", id);
            var result = await _cqrsService.SendCommandAsync<bool>(new DeleteLetterTypeCommand(id));
            return Ok(new { success = result });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error deleting letter type via CQRS: {Id}", id);
            return StatusCode(500, "Internal server error");
        }
    }
}
