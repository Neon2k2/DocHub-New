using DocHub.Core.Interfaces.CQRS;
using DocHub.Shared.DTOs.Tabs;

namespace DocHub.Core.Commands.Tabs;

public record UpdateLetterTypeCommand(
    Guid Id,
    string DisplayName,
    string? Description,
    string DataSourceType,
    string? Department,
    string? FieldConfiguration,
    string? TableSchema,
    bool IsActive
) : ICommand<LetterTypeDefinitionDto>;
