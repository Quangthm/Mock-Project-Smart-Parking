using System.Collections.Concurrent;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SmartParking.IoTService.Application.Assistant.Guest;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

public sealed class AssistantSmokeFallbackLanguageTests
{
    [Theory]
    [InlineData("Open Help → Support in the Driver account menu to cancel.")]
    [InlineData("Sign in as a Driver and open the Help menu to cancel.")]
    public async Task G8RejectedDriverMenuFallsBackToEnglishHandoff(string rejected)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var transport = AssistantPrivacyBoundaryTests.Provider(calls, rejected);
        using var logs = new AssistantPrivacyLogs();
        await using var host = await Start("guest", transport, logs: logs);
        // Replay the smoke publication: cancellation guidance has only a Vietnamese source.
        var corpus = (GuestFaqTests.Corpus)host.Services.GetRequiredService<IPublicKnowledge>();
        corpus.Value = host.Knowledge with { Articles = host.Knowledge.Articles.Select(article =>
            article.Id == "cancellation-refund-guide" ? article with { SourceLocale = "vi", En = article.Vi } : article).ToArray() };
        var answer = await Data(await host.PostGuest("How can I cancel a booking?"));
        var content = answer.GetProperty("content").GetString()!;
        Assert.True(answer.GetProperty("outcome").GetString() == "handoff", answer.GetRawText() + "\n" + string.Join("\n", logs.Lines));
        Assert.Contains("Driver", content);
        Assert.Contains("cancel", content);
        Assert.DoesNotContain("Vietnamese only", content);
        Assert.DoesNotMatch("[À-ỹ]", content);
        Assert.Empty(answer.GetProperty("sources").EnumerateArray());
        Assert.Contains(answer.GetProperty("actions").EnumerateArray(), a => a.GetProperty("type").GetString() == "login");
        Assert.Equal(2, calls.Count);
        Assert.Contains(logs.Lines, line => line.Contains("Repair: rejected"));
    }
}
