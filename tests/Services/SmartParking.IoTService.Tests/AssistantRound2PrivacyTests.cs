using System.Collections.Concurrent;
using System.Text.Json;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

public sealed class AssistantRound2PrivacyTests
{
    [Theory]
    [InlineData("Mật khẩu của tôi là Abc@12345, đổi giúp")]
    [InlineData("mat khau hien tai la Synthetic@482!")]
    [InlineData("password of my account is Synthetic@482!")]
    [InlineData("passcode moi: 583921")]
    [InlineData("access token cua toi = synthetic-83921")]
    [InlineData("refresh token hien tai is synthetic-83921")]
    [InlineData("api key of my account: synthetic-83921")]
    [InlineData("recovery code cua toi la SYNTHETIC-83921")]
    [InlineData("backup code moi SYNTHETIC-83921")]
    [InlineData("password of my account SyntheticSecret")]
    [InlineData("Mật khẩu của tôi SyntheticSecret")]
    [InlineData("password of my account is syntheticsecret characters")]
    [InlineData("password associated with account: synthetic83921")]
    [InlineData("password automatically generated for: synthetic83921")]
    public async Task CredentialsWithConnectingWordsNeverReachProviderOrLogs(string question)
    {
        foreach (var role in new[] { "guest", "driver" })
        {
            var calls = new ConcurrentQueue<JsonElement>();
            using var provider = AssistantPrivacyBoundaryTests.Provider(calls);
            using var logs = new AssistantPrivacyLogs();
            await using var host = await Start(role, provider, logs: logs);
            var answer = role == "guest" ? await Data(await host.PostGuest(question))
                : (await Data(await host.PostChat(await host.OpenConversation(), question, 0))).GetProperty("answer");
            Assert.Equal("system", answer.GetProperty("mode").GetString());
            Assert.Equal("clarification", answer.GetProperty("outcome").GetString());
            Assert.True(answer.GetProperty("content").GetString() is { } content &&
                (content.Contains("không gửi") || content.Contains("do not send")));
            Assert.Empty(calls);
            Assert.DoesNotContain(logs.Lines, line => line.Contains(question, StringComparison.Ordinal));
            Assert.Contains(logs.Lines, line => line.Contains("ProviderCalls: 0"));
        }
    }

    [Theory]
    [InlineData("Tôi quên mật khẩu thì sao?")]
    [InlineData("mat khau can may ky tu?")]
    [InlineData("How do I reset my password?")]
    [InlineData("password of my account is required, why?")]
    [InlineData("Does the passcode need 8 characters?")]
    [InlineData("password minimum length is 8 characters, right?")]
    [InlineData("Mật khẩu tối thiểu là 8 ký tự phải không?")]
    [InlineData("password of my account must contain numbers?")]
    [InlineData("password is not required, why?")]
    [InlineData("password of my account expires after 30 days?")]
    [InlineData("mat khau cua toi khong hoat dong thi sao?")]
    public async Task GeneralCredentialQuestionsRemainFaq(string question)
    {
        var calls = new ConcurrentQueue<JsonElement>();
        using var provider = AssistantRound2Provider.Capture(calls);
        await using var host = await Start("guest", provider);
        await Data(await host.PostGuest(question));
        Assert.Single(calls);
    }
}
