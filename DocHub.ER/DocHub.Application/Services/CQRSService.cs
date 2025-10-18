using DocHub.Core.Interfaces.CQRS;
using MediatR;
using Microsoft.Extensions.Logging;

namespace DocHub.Application.Services;

public interface ICQRSService
{
    Task<TResult> SendCommandAsync<TResult>(ICommand<TResult> command, CancellationToken cancellationToken = default);
    Task SendCommandAsync(ICommand command, CancellationToken cancellationToken = default);
    Task<TResult> SendQueryAsync<TResult>(IQuery<TResult> query, CancellationToken cancellationToken = default);
}

public class CQRSService : ICQRSService
{
    private readonly IMediator _mediator;
    private readonly ILogger<CQRSService> _logger;

    public CQRSService(IMediator mediator, ILogger<CQRSService> logger)
    {
        _mediator = mediator;
        _logger = logger;
    }

    public async Task<TResult> SendCommandAsync<TResult>(ICommand<TResult> command, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Sending command: {CommandType}", command.GetType().Name);
        return await _mediator.Send<TResult>(command, cancellationToken);
    }

    public async Task SendCommandAsync(ICommand command, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Sending command: {CommandType}", command.GetType().Name);
        await _mediator.Send(command, cancellationToken);
    }

    public async Task<TResult> SendQueryAsync<TResult>(IQuery<TResult> query, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Sending query: {QueryType}", query.GetType().Name);
        return await _mediator.Send<TResult>(query, cancellationToken);
    }
}
