using System.Collections.Concurrent;
using Microsoft.Extensions.DependencyInjection;

namespace Krampus.cqrs;

public sealed class Dispatcher(IServiceProvider services) : IDispatcher
{
    private static readonly ConcurrentDictionary<Type, object> Invokers = new();

    public Task<TResult> Send<TResult>(ICommand<TResult> command, CancellationToken ct = default)
        => Dispatch(command, ct);

    public Task<TResult> Query<TResult>(IQuery<TResult> query, CancellationToken ct = default)
        => Dispatch(query, ct);

    private Task<TResult> Dispatch<TResult>(IRequest<TResult> request, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(request);

        var invoker = (RequestInvokerBase<TResult>)Invokers.GetOrAdd(request.GetType(), static requestType =>
        {
            var invokerType = typeof(RequestInvoker<,>).MakeGenericType(requestType, typeof(TResult));
            return Activator.CreateInstance(invokerType)!;
        });

        return invoker.Invoke(request, services, ct);
    }
}

internal abstract class RequestInvokerBase<TResult>
{
    public abstract Task<TResult> Invoke(IRequest<TResult> request, IServiceProvider services, CancellationToken ct);
}

internal sealed class RequestInvoker<TRequest, TResult> : RequestInvokerBase<TResult>
    where TRequest : IRequest<TResult>
{
    public override Task<TResult> Invoke(IRequest<TResult> request, IServiceProvider services, CancellationToken ct)
    {
        var typedRequest = (TRequest)request;
        var handler = services.GetRequiredService<IRequestHandler<TRequest, TResult>>();

        RequestHandlerDelegate<TResult> pipeline = () => handler.Handle(typedRequest, ct);

        // The first registered behavior ends up as the outermost layer
        foreach (var behavior in services.GetServices<IPipelineBehavior<TRequest, TResult>>().Reverse())
        {
            var next = pipeline;
            var current = behavior;
            pipeline = () => current.Handle(typedRequest, next, ct);
        }

        return pipeline();
    }
}