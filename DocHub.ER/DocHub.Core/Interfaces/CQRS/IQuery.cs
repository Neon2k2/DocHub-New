using MediatR;

namespace DocHub.Core.Interfaces.CQRS;

public interface IQuery<out TResult> : IRequest<TResult>
{
}
