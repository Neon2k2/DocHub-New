using DocHub.Core.Queries.Tabs;
using DocHub.Core.Interfaces.CQRS;
using DocHub.Core.Interfaces.Repositories;
using DocHub.Shared.DTOs.Tabs;
using Microsoft.Extensions.Logging;
using MediatR;

namespace DocHub.Application.Handlers.Tabs;

public class GetLetterTypesQueryHandler : IQueryHandler<GetLetterTypesQuery, IEnumerable<LetterTypeDefinitionDto>>
{
    private readonly ILetterTypeDefinitionRepository _letterTypeRepository;
    private readonly ILogger<GetLetterTypesQueryHandler> _logger;

    public GetLetterTypesQueryHandler(
        ILetterTypeDefinitionRepository letterTypeRepository,
        ILogger<GetLetterTypesQueryHandler> logger)
    {
        _letterTypeRepository = letterTypeRepository;
        _logger = logger;
    }

    public async Task<IEnumerable<LetterTypeDefinitionDto>> Handle(GetLetterTypesQuery request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Getting all letter types");

        var letterTypes = await _letterTypeRepository.GetActiveAsync();

        return letterTypes.Select(lt => new LetterTypeDefinitionDto
        {
            Id = lt.Id,
            TypeKey = lt.TypeKey,
            DisplayName = lt.DisplayName,
            Description = lt.Description,
            DataSourceType = lt.DataSourceType,
            Department = lt.Department,
            FieldConfiguration = lt.FieldConfiguration,
            TableSchema = lt.TableSchema,
            IsActive = lt.IsActive,
            CreatedAt = lt.CreatedAt,
            UpdatedAt = lt.UpdatedAt
        });
    }
}
