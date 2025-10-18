using DocHub.Core.Commands.Tabs;
using DocHub.Core.Interfaces.CQRS;
using DocHub.Core.Interfaces.Repositories;
using Microsoft.Extensions.Logging;
using MediatR;

namespace DocHub.Application.Handlers.Tabs;

public class DeleteLetterTypeCommandHandler : ICommandHandler<DeleteLetterTypeCommand, bool>
{
    private readonly ILetterTypeDefinitionRepository _letterTypeRepository;
    private readonly ILogger<DeleteLetterTypeCommandHandler> _logger;

    public DeleteLetterTypeCommandHandler(
        ILetterTypeDefinitionRepository letterTypeRepository,
        ILogger<DeleteLetterTypeCommandHandler> logger)
    {
        _letterTypeRepository = letterTypeRepository;
        _logger = logger;
    }

    public async Task<bool> Handle(DeleteLetterTypeCommand request, CancellationToken cancellationToken)
    {
        _logger.LogInformation("Deleting letter type: {Id}", request.Id);

        var letterType = await _letterTypeRepository.GetByIdAsync(request.Id);
        if (letterType == null)
        {
            _logger.LogWarning("Letter type not found for deletion: {Id}", request.Id);
            return false;
        }

        // Soft delete by setting IsActive to false
        letterType.IsActive = false;
        letterType.UpdatedAt = DateTime.UtcNow;
        
        await _letterTypeRepository.UpdateAsync(letterType);
        
        _logger.LogInformation("Successfully deleted letter type: {Id}", request.Id);
        return true;
    }
}
