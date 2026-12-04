using SmartParking.IoTService.Application.Assistant.Guest;
using SmartParking.IoTService.Application.Assistant.Knowledge;
using SmartParking.IoTService.Application.Assistant.Management;

namespace SmartParking.IoTService.Tests;

// SPARK-273 TM: extracted from AuthenticatedChatTests.Answers (was the private nested class Adapter; TM-b rename); created only by ChatAnswers.Create.
internal sealed class ChatAnswersProviderAdapter(ChatAnswers owner,PublicKnowledge corpus,PublicArticle article):IManagedAnswerProvider
{
    public Task<GroundedReply> GenerateAsync(string provider,string model,string secret,string message,CancellationToken ct){Interlocked.Increment(ref owner.Generations);return KnowledgeAsync(message,ct);}
    public async Task<GroundedReply> KnowledgeAsync(string message,CancellationToken ct)
    {
        Interlocked.Increment(ref owner.Calls);owner.Inputs.Add(message);owner.Entered.TrySetResult();
        if(owner.Block)await owner.Release.Task; // Deliberately noncooperative to exercise timeout/late completion.
        if(owner.Fail)throw new DemoGroundedUnavailableException(DemoGroundedFailure.Network);
        return new("Synthetic public answer",[new(owner.Invalid?"foreign-source":article.Id,corpus.Version,article.TitleEn,article.En)],"private-provider","private-model","knowledge");
    }
}
