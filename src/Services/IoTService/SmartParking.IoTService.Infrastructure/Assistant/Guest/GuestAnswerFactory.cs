using System.Diagnostics.Metrics;
using SmartParking.IoTService.Application.Assistant.Guest;
using SmartParking.IoTService.Application.Assistant.Knowledge;
using SmartParking.IoTService.Application.Assistant.Management;
using SmartParking.IoTService.Infrastructure.Assistant.Knowledge;

namespace SmartParking.IoTService.Infrastructure.Assistant.Guest;

public sealed class GuestAnswerFactory(IHttpClientFactory? clients = null, IMeterFactory? meters = null,
    FaqLlmOptions? faqLlm = null) : IGuestAnswerFactory
{
    private readonly Histogram<double>? duration = ProviderTransport.CreateDuration(meters);
    public IManagedAnswerProvider Create(PublicKnowledge knowledge, PublicArticle article, string locale, string? presentationInstruction = null) =>
        new GuestArticleAnswer(knowledge, article, locale, clients, duration, presentationInstruction);

    public IManagedAnswerProvider CreateKnowledgeChat(KnowledgeChatRequest request, PublicKnowledge knowledge, Func<CancellationToken, Task<GroundedReply>> legacyFallback) =>
        new KnowledgeChatAnswer(new KnowledgeChatGenerator(clients, duration, faqLlm?.ThinkingLevel ?? new FaqLlmOptions().ThinkingLevel),
            request, legacyFallback);
}
