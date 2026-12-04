using MediatR;
namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed class ChatDeadlineBehavior<TRequest,TResponse>(ChatBudget budget) : IPipelineBehavior<TRequest,TResponse> where TRequest : notnull
{
    public async Task<TResponse> Handle(TRequest request, RequestHandlerDelegate<TResponse> next, CancellationToken ct)
    {
        if (request is not (CreateConversation or ResetConversation or SendChat or ReadChat or ListChat or GetAssistantCapabilitiesQuery or RestoreConversation)) return await next(ct);
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
        deadline.CancelAfter(budget.Remaining);
        try { return await next(deadline.Token); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { throw new ChatFailure(504,"REQUEST_TIMEOUT"); }
    }
}
