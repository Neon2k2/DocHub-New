using DocHub.Core.Queries.Tabs;
using DocHub.Core.Interfaces.CQRS;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Shared.DTOs.Tabs;
using Microsoft.Extensions.Logging;
using MediatR;

namespace DocHub.Application.Handlers.Tabs;

public class GetLetterTypeByKeyQueryHandler : IQueryHandler<GetLetterTypeByKeyQuery, LetterTypeDefinitionDto?>
{
    private readonly ILetterTypeDefinitionRepository _letterTypeRepository;
    private readonly ILogger<GetLetterTypeByKeyQueryHandler> _logger;

    public GetLetterTypeByKeyQueryHandler(
        ILetterTypeDefinitionRepository letterTypeRepository,
        ILogger<GetLetterTypeByKeyQueryHandler> logger)
    {
        _letterTypeRepository = letterTypeRepository;
        _logger = logger;
    }

    public async Task<LetterTypeDefinitionDto?> Handle(GetLetterTypeByKeyQuery request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Getting letter type by key: {TypeKey}", request.TypeKey);

        var letterType = await _letterTypeRepository.GetByTypeKeyAsync(request.TypeKey);
        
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
