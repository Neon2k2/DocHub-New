using DocHub.Core.Interfaces.CQRS;

namespace DocHub.Core.Commands.Tabs;

public record DeleteLetterTypeCommand(Guid Id) : ICommand<bool>;
