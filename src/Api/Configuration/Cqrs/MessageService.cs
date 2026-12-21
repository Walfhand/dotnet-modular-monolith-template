using Wolverine;
using IMessage = QuickApi.Abstractions.Cqrs.IMessage;

namespace Api.Configuration.Cqrs;

internal sealed class MessageService(IMessageBus bus) : IMessage
{
    public Task<TResult> InvokeAsync<TResult>(object message, CancellationToken ct = default) =>
        bus.InvokeAsync<TResult>(message, ct);

    public Task InvokeAsync(object message, CancellationToken ct = default) =>
        bus.InvokeAsync(message, ct);
}
