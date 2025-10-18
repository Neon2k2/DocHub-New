using DocHub.Core.Queries.Tabs;
using DocHub.Core.Interfaces.CQRS;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Shared.DTOs.Tabs;
using Microsoft.Extensions.Logging;
using MediatR;

namespace DocHub.Application.Handlers.Tabs;

public class GetLetterTypeByIdQueryHandler : IQueryHandler<GetLetterTypeByIdQuery, LetterTypeDefinitionDto?>
{
    private readonly ILetterTypeDefinitionRepository _letterTypeRepository;
    private readonly ILogger<GetLetterTypeByIdQueryHandler> _logger;

    public GetLetterTypeByIdQueryHandler(
        ILetterTypeDefinitionRepository letterTypeRepository,
        ILogger<GetLetterTypeByIdQueryHandler> logger)
    {
        _letterTypeRepository = letterTypeRepository;
        _logger = logger;
    }

    public async Task<LetterTypeDefinitionDto?> Handle(GetLetterTypeByIdQuery request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Getting letter type by ID: {Id}", request.Id);

        var letterType = await _letterTypeRepository.GetByIdWithFieldsAsync(request.Id);
        
        if (letterType == null)
            return null;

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
