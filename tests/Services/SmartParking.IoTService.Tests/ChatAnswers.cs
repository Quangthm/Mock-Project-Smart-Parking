using SmartParking.IoTService.Application.Assistant.Guest;
using SmartParking.IoTService.Application.Assistant.Knowledge;
using SmartParking.IoTService.Application.Assistant.Management;

namespace SmartParking.IoTService.Tests;

// SPARK-273 TM: extracted from AuthenticatedChatTests (was the private nested AuthenticatedChatTests.Answers;
// renamed because GuestFaqTests.Answers is now the top-level FakeGuestAnswerFactory).
internal sealed class ChatAnswers : IGuestAnswerFactory
{
    public int Calls;public int Generations;public bool Block,Invalid,Fail;public List<string> Inputs=[];
    public TaskCompletionSource Entered=new(TaskCreationOptions.RunContinuationsAsynchronously),Release=new(TaskCreationOptions.RunContinuationsAsynchronously);
    public IManagedAnswerProvider CreateKnowledgeChat(KnowledgeChatRequest request, PublicKnowledge knowledge, Func<CancellationToken, Task<GroundedReply>> legacyFallback) =>
        throw new NotSupportedException("Knowledge chat requires a dedicated test fixture.");
    public IManagedAnswerProvider Create(PublicKnowledge corpus, PublicArticle article, string locale, string? presentationInstruction = null)
        => new ChatAnswersProviderAdapter(this, corpus, article);
}
