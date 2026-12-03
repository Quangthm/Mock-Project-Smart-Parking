using System.Net;
using SmartParking.IoTService.Application.Assistant.Chat;

namespace SmartParking.IoTService.Tests;

public sealed class AssistantHistoryTests
{
    [Fact]
    public async Task NewKeepsBothTranscriptsAndCreationReplayKeepsItsTitle()
    {
        await using var f = await AuthenticatedChatFixture.Create();
        var key = Guid.NewGuid();
        var first = await f.Conversation(key);
        await f.Data(await f.Post($"/api/assistant/conversations/{first}/messages",
            new { clientMessageId = Guid.NewGuid(), expectedRevision = 0, message = "payment" }));
        var second = await f.Conversation();
        Assert.NotEqual(first, second);
        Assert.Equal(first, await f.Conversation(key));
        var rows = (await f.Data(await f.Get("/api/assistant/conversations"))).GetProperty("items").EnumerateArray().ToArray();
        Assert.Equal(2, rows.Length);
        Assert.Contains(rows, row => row.GetProperty("id").GetGuid() == first && row.GetProperty("title").GetString() == "Chat 1");
        Assert.Contains(rows, row => row.GetProperty("id").GetGuid() == second && row.GetProperty("title").GetString() == "Chat 2");
        Assert.Equal(2, (await f.Data(await f.Get($"/api/assistant/conversations/{first}/messages"))).GetProperty("items").GetArrayLength());
        Assert.Empty((await f.Data(await f.Get($"/api/assistant/conversations/{second}/messages"))).GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task DeleteAndRestoreKeepOtherChatAndDoNotRenumberIt()
    {
        await using var f = await AuthenticatedChatFixture.Create();
        var first = await f.Conversation();
        var second = await f.Conversation();
        await f.Data(await f.Post($"/api/assistant/conversations/{first}/reset", new { }));
        Assert.Equal(HttpStatusCode.NotFound, (await f.Get($"/api/assistant/conversations/{first}/messages")).StatusCode);
        Assert.Single((await f.Data(await f.Get("/api/assistant/conversations"))).GetProperty("items").EnumerateArray());
        var deleted = Assert.Single((await f.Data(await f.Get("/api/assistant/conversations/deleted"))).GetProperty("items").EnumerateArray());
        Assert.Equal(first, deleted.GetProperty("id").GetGuid());
        Assert.Equal(f.Clock.Now.AddDays(7), deleted.GetProperty("expiresAt").GetDateTimeOffset());
        var third = await f.Conversation();
        Assert.Equal("Chat 3", (await f.Data(await f.Get($"/api/assistant/conversations/{third}"))).GetProperty("title").GetString());
        var restored = await f.Data(await f.Post($"/api/assistant/conversations/{first}/restore", new { }));
        Assert.Equal("Chat 1", restored.GetProperty("title").GetString());
        Assert.Equal(System.Text.Json.JsonValueKind.Null, restored.GetProperty("deletedAt").ValueKind);
        Assert.Equal("Chat 2", (await f.Data(await f.Get($"/api/assistant/conversations/{second}"))).GetProperty("title").GetString());
        Assert.Empty((await f.Data(await f.Get("/api/assistant/conversations/deleted"))).GetProperty("items").EnumerateArray());
        var replay = await f.Data(await f.Post($"/api/assistant/conversations/{first}/restore", new { }));
        Assert.Equal(restored.GetProperty("revision").GetInt64(), replay.GetProperty("revision").GetInt64());
    }

    [Theory]
    [InlineData(-1, true)]
    [InlineData(0, false)]
    [InlineData(1, false)]
    public async Task RestoreUsesServerSevenDayDeadline(int secondsFromDeadline, bool allowed)
    {
        await using var f = await AuthenticatedChatFixture.Create();
        var id = await f.Conversation();
        await f.Data(await f.Post($"/api/assistant/conversations/{id}/reset", new { }));
        f.Clock.Now = f.Clock.Now.AddDays(7).AddSeconds(secondsFromDeadline);
        var response = await f.Post($"/api/assistant/conversations/{id}/restore", new { }, f.Token());
        Assert.Equal(allowed ? HttpStatusCode.OK : HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(0, f.Answers.Calls);
    }

    [Fact]
    public async Task TrashRestoreAndDeleteCannotCrossAccountOrRole()
    {
        await using var f = await AuthenticatedChatFixture.Create();
        var id = await f.Conversation();
        await f.Data(await f.Post($"/api/assistant/conversations/{id}/reset", new { }));
        foreach (var token in new[] { f.Token(Guid.NewGuid()), f.Token(role: "owner"), f.Token(role: "admin") })
        {
            Assert.Empty((await f.Data(await f.Get("/api/assistant/conversations/deleted", token))).GetProperty("items").EnumerateArray());
            Assert.Equal(HttpStatusCode.NotFound, (await f.Post($"/api/assistant/conversations/{id}/restore", new { accountId = f.Account }, token)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await f.Post($"/api/assistant/conversations/{id}/reset", new { }, token)).StatusCode);
        }
        Assert.Equal(HttpStatusCode.Unauthorized, (await f.Get("/api/assistant/conversations/deleted", "")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await f.Post($"/api/assistant/conversations/{id}/restore", new { }, "")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await f.Get("/api/assistant/conversations/deleted", f.Token(role: "operator"))).StatusCode);
        Assert.Equal(0, f.Answers.Calls);
    }

    [Fact]
    public async Task HistoryCursorIsBoundToListKindRoleAndAccountAndPagesWithoutDuplicates()
    {
        await using var f = await AuthenticatedChatFixture.Create();
        for (var i = 0; i < 3; i++) await f.Conversation();
        var first = await f.Data(await f.Get("/api/assistant/conversations?limit=1"));
        var cursor = Uri.EscapeDataString(first.GetProperty("nextCursor").GetString()!);
        var page = await f.Data(await f.Get($"/api/assistant/conversations?limit=1&cursor={cursor}"));
        Assert.NotEqual(first.GetProperty("items")[0].GetProperty("id").GetGuid(), page.GetProperty("items")[0].GetProperty("id").GetGuid());
        Assert.Equal(HttpStatusCode.BadRequest, (await f.Get($"/api/assistant/conversations/deleted?limit=1&cursor={cursor}")).StatusCode);
        foreach (var token in new[] { f.Token(Guid.NewGuid()), f.Token(role: "owner") })
            Assert.Equal(HttpStatusCode.BadRequest, (await f.Get($"/api/assistant/conversations?limit=1&cursor={cursor}", token)).StatusCode);
    }

    [Fact]
    public async Task RestoringDeletedChatDoesNotResumeCancelledGeneration()
    {
        await using var f = await AuthenticatedChatFixture.Create();
        var id = await f.Conversation();
        var scope = new ChatScope(f.Account, "driver");
        var key = Guid.NewGuid();
        await f.Store.Admit(scope, new SendChat(id, key, 0, "payment"), "synthetic-fingerprint", new ChatSnapshot(0, "synthetic", "test"), 20000, default);
        await f.Data(await f.Post($"/api/assistant/conversations/{id}/reset", new { }));
        await f.Data(await f.Post($"/api/assistant/conversations/{id}/restore", new { }));
        Assert.False(await f.Store.DispatchAllowed(scope, id, key, default));
        var result = await f.Data(await f.Get($"/api/assistant/conversations/{id}/requests/{key}"));
        Assert.Equal("cancelled", result.GetProperty("state").GetString());
        Assert.Equal(0, f.Answers.Calls);
    }
}
