using SmartParking.IoTService.Application.Assistant.Knowledge;
using SmartParking.IoTService.Application.Assistant.Management;

namespace SmartParking.IoTService.Application.Assistant.Guest;

public interface IGuestAnswerFactory
{
    IManagedAnswerProvider Create(PublicKnowledge knowledge, PublicArticle article, string locale, string? presentationInstruction = null);
    IManagedAnswerProvider CreateKnowledgeChat(KnowledgeChatRequest request, PublicKnowledge knowledge, Func<CancellationToken, Task<GroundedReply>> legacyFallback);
}
