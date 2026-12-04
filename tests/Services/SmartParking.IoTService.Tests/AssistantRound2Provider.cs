using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace SmartParking.IoTService.Tests;

internal static class AssistantRound2Provider
{
    internal static KnowledgeChatProviderTransport Capture(ConcurrentQueue<JsonElement> calls) => new(async (request, ct) =>
    {
        using var wire = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
        using var input = JsonDocument.Parse(wire.RootElement.GetProperty("contents")[0].GetProperty("parts")[0].GetProperty("text").GetString()!);
        var payload = input.RootElement;
        calls.Enqueue(payload.Clone());
        var en = payload.GetProperty("answerLanguage").GetString() == "en";
        var text = JsonSerializer.Serialize(new { kind = "answer", reply = en
            ? "A monthly pass does not reserve capacity while the vehicle is outside. Consult the applicable published terms."
            : "Gói tháng không giữ sức chứa khi xe ở ngoài; đây là hướng dẫn chung theo chính sách áp dụng.", sourceIds = new[] { "monthly-yearly-guide" } });
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { candidates = new[] { new { finishReason = "STOP", content = new { role = "model", parts = new[] { new { text } } } } } }) };
    });
}
