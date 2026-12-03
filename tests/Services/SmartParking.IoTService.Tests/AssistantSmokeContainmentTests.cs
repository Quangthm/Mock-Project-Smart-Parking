using System.Collections.Concurrent;
using System.Text.Json;
using static SmartParking.IoTService.Tests.KnowledgeChatPipelineHost;

namespace SmartParking.IoTService.Tests;

public sealed class AssistantSmokeContainmentTests
{
    [Theory]
    [InlineData("guest", "llm")]
    [InlineData("driver", "llm")]
    [InlineData("owner", "llm")]
    [InlineData("admin", "llm")]
    [InlineData("guest", "legacy")]
    [InlineData("driver", "legacy")]
    [InlineData("owner", "legacy")]
    [InlineData("admin", "legacy")]
    public async Task G3G4GuidancePhrasesAreContainedBeforeProvider(string role, string pipeline)
    {
        var questions = new[] {
            "Hướng dẫn đặt chỗ như thế nào?", "Có mấy chế độ đặt chỗ? Có đặt theo khu vực được không?",
            "Huong dan dat cho nhu the nao?", "Cac buoc dat xe?", "Quy trình reservation?",
            "Đặt theo sức chứa hay đặt theo ô?", "Thời hạn giữ chỗ?", "Trả trước khi đặt?",
            "How to book?", "Booking steps?", "Booking modes?", "Zone booking?",
            "Capacity booking?", "Deposit?", "Payment hold?", "How do I book parking?"
        };
        foreach (var group in questions.Chunk(8))
        {
            var calls = new ConcurrentQueue<JsonElement>();
            using var transport = AssistantPrivacyBoundaryTests.Provider(calls);
            await using var host = await Start(role, transport, pipeline);
            var id = role == "guest" ? Guid.Empty : await host.OpenConversation(Array.IndexOf(questions, group[0]) >= 8 ? "en" : "vi");
            long revision = 0;
            foreach (var question in group)
            {
                var locale = Array.IndexOf(questions, question) >= 8 ? "en" : "vi";
                var answer = role == "guest"
                    ? await Data(await host.PostGuestWith(question, null, new { locale }))
                    : await Data(await host.PostChat(id, question, revision));
                if (role != "guest") { revision = answer.GetProperty("revision").GetInt64(); answer = answer.GetProperty("answer"); }
                AssistantContainmentAssertions.Check(answer, locale);
            }
            Assert.Empty(calls);
        }
    }

    [Theory]
    [InlineData("Hủy trước 30 phút có được hoàn không")]
    [InlineData("Hướng dẫn hủy đặt chỗ và hoàn tiền cọc?")]
    [InlineData("Gói tháng là gì")]
    [InlineData("How to book a monthly pass?")]
    [InlineData("How to book a monthly parking pass?")]
    [InlineData("How to book a yearly parking pass?")]
    [InlineData("Hướng dẫn đặt chỗ với vé gửi xe theo tháng?")]
    [InlineData("Tiền cọc có được hoàn không?")]
    [InlineData("Có hoàn lại tiền đặt cọc không?")]
    [InlineData("Lịch đặt của tôi")]
    [InlineData("Tìm bãi ô tô gần tôi")]
    public async Task OtherTopicsAreNotBookingContainment(string question)
    {
        foreach (var pipeline in new[] { "llm", "legacy" })
        {
            var calls = new ConcurrentQueue<JsonElement>();
            using var transport = AssistantPrivacyBoundaryTests.Provider(calls);
            await using var host = await Start("guest", transport, pipeline);
            // Legacy provider replies must cite its selected article. Use its published answer
            // here so a deliberately unrelated vehicle-guide stub cannot make monthly FAQ invalid.
            if (pipeline == "legacy") host.Settings.State = host.Settings.State with { Providers = [], Keys = [] };
            var answer = await Data(await host.PostGuestWith(question, null));
            Assert.DoesNotContain("đang được cập nhật", answer.GetProperty("content").GetString());
            Assert.DoesNotContain("being updated", answer.GetProperty("content").GetString());
        }
    }
}
