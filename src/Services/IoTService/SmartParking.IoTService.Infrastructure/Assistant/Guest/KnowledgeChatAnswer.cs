using SmartParking.IoTService.Application.Assistant.Knowledge;
using SmartParking.IoTService.Application.Assistant.Management;
using SmartParking.IoTService.Infrastructure.Assistant.Knowledge;

namespace SmartParking.IoTService.Infrastructure.Assistant.Guest;

internal sealed class KnowledgeChatAnswer(KnowledgeChatGenerator generator, KnowledgeChatRequest request,
    Func<CancellationToken, Task<GroundedReply>> legacyFallback) : IManagedAnswerProvider
{
    public Task<GroundedReply> GenerateAsync(string provider, string model, string secret, string message, CancellationToken ct) =>
        generator.GenerateAsync(request, provider, model, secret, ct);

    public Task<GroundedReply> KnowledgeAsync(string message, CancellationToken ct) =>
        legacyFallback(ct);
}
