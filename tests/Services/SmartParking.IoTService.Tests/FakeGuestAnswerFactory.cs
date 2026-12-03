using SmartParking.IoTService.Application.Assistant.Guest;
using SmartParking.IoTService.Application.Assistant.Knowledge;
using SmartParking.IoTService.Application.Assistant.Management;

namespace SmartParking.IoTService.Tests;

// SPARK-273 TM: extracted from GuestFaqTests (was the nested GuestFaqTests.Answers); TM-b rename. A Guest FAQ test double: the IGuestAnswerFactory whose Create returns itself as the IManagedAnswerProvider.
internal sealed class FakeGuestAnswerFactory : IGuestAnswerFactory, IManagedAnswerProvider
{
    public int Calls; public int Generations; public string LastQuestion = ""; public bool Stall; public string? Invalid; public Exception? Fail; public Action? BeforeAnswer;
    public TaskCompletionSource TwoCalls = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private GroundedSource source = new("booking-guide", "test-v1", "Guidance", "Synthetic public guidance.");
    public IManagedAnswerProvider CreateKnowledgeChat(KnowledgeChatRequest request, PublicKnowledge knowledge, Func<CancellationToken, Task<GroundedReply>> legacyFallback) =>
        throw new NotSupportedException("Knowledge chat requires a dedicated test fixture.");
    public IManagedAnswerProvider Create(PublicKnowledge knowledge, PublicArticle article, string locale, string? presentationInstruction = null)
    { source = new(article.Id, knowledge.Version, locale == "en" ? article.TitleEn : article.TitleVi, locale == "en" ? article.En : article.Vi); return this; }
    public Task<GroundedReply> GenerateAsync(string provider, string model, string secret, string message, CancellationToken ct)
    { Generations++; LastQuestion = message; return Fail is null ? KnowledgeAsync(message, ct) : Task.FromException<GroundedReply>(Fail); }
    public Task<GroundedReply> KnowledgeAsync(string message, CancellationToken ct)
    {
        if (Interlocked.Increment(ref Calls) >= 2) TwoCalls.TrySetResult();
        BeforeAnswer?.Invoke();
        if (Stall) return new TaskCompletionSource<GroundedReply>().Task;
        var outputSource = Invalid == "wrong-id" ? source with { ArticleId = "private-draft" } : Invalid == "old-version" ? source with { Version = "old" } : source;
        return Task.FromResult(new GroundedReply(Invalid == "oversized" ? new string('x', 8001) : source.Excerpt, [outputSource], "private-provider", "private-model", "knowledge"));
    }
}
