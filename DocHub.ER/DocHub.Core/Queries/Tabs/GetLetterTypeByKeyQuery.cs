using DocHub.Core.Interfaces.CQRS;
using DocHub.Shared.DTOs.Tabs;

namespace DocHub.Core.Queries.Tabs;

public record GetLetterTypeByKeyQuery(string TypeKey) : IQuery<LetterTypeDefinitionDto?>;
