using DocHub.Core.Interfaces.CQRS;
using DocHub.Shared.DTOs.Tabs;

namespace DocHub.Core.Commands.Tabs;

public record CreateLetterTypeCommand(
    string TypeKey,
    string DisplayName,
    string? Description,
    string DataSourceType,
    string? Department,
    string? FieldConfiguration,
    string? TableSchema,
    string UserId
) : ICommand<LetterTypeDefinitionDto>;
