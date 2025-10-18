using MediatR;

namespace DocHub.Core.Interfaces.CQRS;

public interface ICommand : IRequest
{
}

public interface ICommand<out TResult> : ICommand, IRequest<TResult>
{
}
