using DocHub.Core.Commands.Tabs;
using DocHub.Core.Interfaces.CQRS;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Core.Entities;
using DocHub.Shared.DTOs.Tabs;
using Microsoft.Extensions.Logging;
using MediatR;

namespace DocHub.Application.Handlers.Tabs;

public class CreateLetterTypeCommandHandler : ICommandHandler<CreateLetterTypeCommand, LetterTypeDefinitionDto>
{
    private readonly ILetterTypeDefinitionRepository _letterTypeRepository;
    private readonly ILogger<CreateLetterTypeCommandHandler> _logger;

    public CreateLetterTypeCommandHandler(
        ILetterTypeDefinitionRepository letterTypeRepository,
        ILogger<CreateLetterTypeCommandHandler> logger)
    {
        _letterTypeRepository = letterTypeRepository;
        _logger = logger;
    }

    public async Task<LetterTypeDefinitionDto> Handle(CreateLetterTypeCommand request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Creating letter type with key: {TypeKey}", request.TypeKey);

        // Check if letter type already exists
        var existing = await _letterTypeRepository.GetByTypeKeyAsync(request.TypeKey);
        if (existing != null)
        {
            throw new InvalidOperationException($"A letter type with key '{request.TypeKey}' already exists.");
        }

        // Create new letter type
        var letterType = new LetterTypeDefinition
        {
            TypeKey = request.TypeKey,
            DisplayName = request.DisplayName,
            Description = request.Description,
            DataSourceType = request.DataSourceType,
            Department = request.Department ?? string.Empty,
            FieldConfiguration = request.FieldConfiguration,
            TableSchema = request.TableSchema,
            IsActive = true
        };

        await _letterTypeRepository.AddAsync(letterType);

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
