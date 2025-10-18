using DocHub.Core.Commands.Tabs;
using DocHub.Core.Interfaces.CQRS;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Shared.DTOs.Tabs;
using Microsoft.Extensions.Logging;
using MediatR;

namespace DocHub.Application.Handlers.Tabs;

public class UpdateLetterTypeCommandHandler : ICommandHandler<UpdateLetterTypeCommand, LetterTypeDefinitionDto>
{
    private readonly ILetterTypeDefinitionRepository _letterTypeRepository;
    private readonly ILogger<UpdateLetterTypeCommandHandler> _logger;

    public UpdateLetterTypeCommandHandler(
        ILetterTypeDefinitionRepository letterTypeRepository,
        ILogger<UpdateLetterTypeCommandHandler> logger)
    {
        _letterTypeRepository = letterTypeRepository;
        _logger = logger;
    }

    public async Task<LetterTypeDefinitionDto> Handle(UpdateLetterTypeCommand request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Updating letter type: {Id}", request.Id);

        var letterType = await _letterTypeRepository.GetByIdAsync(request.Id);
        if (letterType == null)
        {
            throw new InvalidOperationException($"Letter type with ID '{request.Id}' not found.");
        }

        // Update properties
        letterType.DisplayName = request.DisplayName;
        letterType.Description = request.Description;
        letterType.DataSourceType = request.DataSourceType;
        letterType.Department = request.Department ?? string.Empty;
        letterType.FieldConfiguration = request.FieldConfiguration;
        letterType.TableSchema = request.TableSchema;
        letterType.IsActive = request.IsActive;
        letterType.UpdatedAt = DateTime.UtcNow;

        await _letterTypeRepository.UpdateAsync(letterType);

        return new LetterTypeDefinitionDto
        {
            Id = letterType.Id,
            TypeKey = letterType.TypeKey,
            DisplayName = letterType.DisplayName,
            Description = letterType.Description,
            DataSourceType = letterType.DataSourceType,
            Department = letterType.Department,
            FieldConfiguration = letterType.FieldConfiguration,
            TableSchema = letterType.TableSchema,
            IsActive = letterType.IsActive,
            CreatedAt = letterType.CreatedAt,
            UpdatedAt = letterType.UpdatedAt
        };
    }
}
