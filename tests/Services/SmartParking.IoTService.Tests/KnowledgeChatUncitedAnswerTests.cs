using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

// SPARK-273 Task A: an uncited answer is navigation-only guidance and is delivered as a handoff.
public sealed class KnowledgeChatUncitedAnswerTests
{
    private const string VehicleQuestion = "Which vehicle types does SmartPark support?";
    private const string DriverRoute = "Open Booking → Payment history and choose Download PDF when it is available.";
    private const string OwnerRoute = "Open Business → Policies → Policy Settings and choose Edit Policy for the lot.";
    private const string GuestRoute = "Choose Find parking on the home page to start a search.";
    private const string AdminRoute = "Open System → AI Chatbot and use the System chatbot switch.";

    [Theory]
    [InlineData("guest", GuestRoute)]
    [InlineData("driver", DriverRoute)]
    [InlineData("owner", OwnerRoute)]
    [InlineData("admin", AdminRoute)]
    public async Task UncitedAnswerIsDeliveredAsHandoffWithoutSources(string role, string reply)
    {
        var calls = new ConcurrentQueue<string>();
        using var transport = Provider(calls, "answer", reply, []);
        await using var host = await Start(role, transport);

        var answer = await Ask(host, role, VehicleQuestion);

        Assert.Single(calls);
        Assert.Equal("ai", answer.GetProperty("mode").GetString());
        Assert.Equal("handoff", answer.GetProperty("outcome").GetString());
        Assert.Equal(reply, answer.GetProperty("content").GetString());
        Assert.Empty(answer.GetProperty("sources").EnumerateArray());
        Assert.Empty(answer.GetProperty("actions").EnumerateArray());
    }

    [Fact]
    public async Task UncitedGuestAnswerThatAsksToSignInOffersLogin()
    {
        const string reply = "Please sign in as a Driver, then open Search Parking.";
        var calls = new ConcurrentQueue<string>();
        using var transport = Provider(calls, "answer", reply, []);
        await using var host = await Start("guest", transport);

        var answer = await Ask(host, "guest", VehicleQuestion);

        Assert.Equal("handoff", answer.GetProperty("outcome").GetString());
        Assert.Equal("login", Assert.Single(answer.GetProperty("actions").EnumerateArray()).GetProperty("type").GetString());
    }

    [Fact]
    public async Task CitedAnswerStaysAnswered()
    {
        var calls = new ConcurrentQueue<string>();
        using var transport = Provider(calls, "answer", DriverRoute, ["payment-guide"]);
        await using var host = await Start("driver", transport);

        var answer = await Ask(host, "driver", VehicleQuestion);

        Assert.Equal("ai", answer.GetProperty("mode").GetString());
        Assert.Equal("answered", answer.GetProperty("outcome").GetString());
        Assert.Equal("payment-guide", Assert.Single(answer.GetProperty("sources").EnumerateArray()).GetProperty("articleId").GetString());
    }

    // Unknown IDs (for example an invented "business-policies"), action claims and wrong screens still fall back.
    // SPARK-273 TH: uncited or wrong-screen replies get one rewrite first (2 calls); this provider repeats the reply.
    [Theory]
    [InlineData("guest", "answer", GuestRoute, "business-policies", 1)]
    [InlineData("owner", "answer", OwnerRoute, "business-policies", 1)]
    [InlineData("owner", "handoff", OwnerRoute, "business-policies", 1)]
    [InlineData("driver", "answer", DriverRoute, "payment-guide,business-policies", 1)]
    // Uncited content that names no screen of the role is not route guidance.
    [InlineData("guest", "answer", "SmartPark supports trucks up to 40 tonnes for 5,000 VND per hour.", null, 2)]
    [InlineData("owner", "answer", "Refunds are always 100% for any cancellation.", null, 2)]
    [InlineData("driver", "answer", "Use Menu tài khoản and Settings to change it.", null, 2)]
    // A claimed action is never rewritten.
    [InlineData("driver", "answer", "Mình đã hủy giúp bạn.", null, 1)]
    [InlineData("guest", "answer", "Contact the facility through Help → Support.", null, 2)]
    [InlineData("admin", "answer", "Please check Lot Status & 3D Map for live bays.", null, 2)]
    public async Task UncitedOrInventedReplyThatFailsChecksFallsBack(string role, string kind, string reply, string? sourceId,
        int providerCalls)
    {
        var calls = new ConcurrentQueue<string>();
        using var transport = Provider(calls, kind, reply, sourceId is null ? [] : sourceId.Split(','));
        await using var host = await Start(role, transport);

        var answer = await Ask(host, role, VehicleQuestion);

        Assert.Equal(providerCalls, calls.Count);
        Assert.Equal("knowledge", answer.GetProperty("mode").GetString());
        Assert.Equal("answered", answer.GetProperty("outcome").GetString());
        Assert.Equal("vehicle-guide", Assert.Single(answer.GetProperty("sources").EnumerateArray()).GetProperty("articleId").GetString());
        Assert.NotEqual(reply, answer.GetProperty("content").GetString());
    }

    private static async Task<JsonElement> Ask(KnowledgeChatPipelineHost host, string role, string question)
    {
        if (role == "guest") return await Data(await host.PostGuest(question));
        var conversation = await host.OpenConversation();
        var result = await Data(await host.PostChat(conversation, question, 0));
        Assert.Equal("completed", result.GetProperty("state").GetString());
        return result.GetProperty("answer");
    }

    private static KnowledgeChatProviderTransport Provider(ConcurrentQueue<string> calls, string kind, string reply,
        string[] sourceIds) => new((request, _) =>
    {
        calls.Enqueue(request.RequestUri!.AbsolutePath);
        var text = JsonSerializer.Serialize(new { kind, reply, sourceIds });
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = JsonContent.Create(new
            {
                candidates = new[] { new { finishReason = "STOP", content = new { role = "model", parts = new[] { new { text } } } } }
            })
        });
    });
}
