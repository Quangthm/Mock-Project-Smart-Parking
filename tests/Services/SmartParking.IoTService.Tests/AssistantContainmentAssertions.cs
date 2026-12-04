using System.Text.Json;
using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Tests;

internal static class AssistantContainmentAssertions
{
    internal const string Vi = "Thông tin hướng dẫn đặt chỗ này đang được cập nhật. Bạn có thể tìm bãi và kiểm tra thông tin đặt chỗ trực tiếp trên màn hình Search Parking.";
    internal const string En = "This booking guidance is being updated. You can find parking and review booking information directly on the Search Parking screen.";
    internal static void Check(GuestReply answer, string locale)
    {
        Assert.Equal("system", answer.Mode);
        Assert.Equal("clarification", answer.Outcome);
        Assert.Equal(locale == "en" ? En : Vi, answer.Content);
        Assert.Empty(answer.Sources); Assert.Empty(answer.Cards); Assert.Empty(answer.Actions);
    }
    internal static void Check(JsonElement answer, string locale)
    {
        Assert.Equal("system", answer.GetProperty("mode").GetString());
        Assert.Equal("clarification", answer.GetProperty("outcome").GetString());
        Assert.Equal(locale == "en" ? En : Vi, answer.GetProperty("content").GetString());
        Assert.Empty(answer.GetProperty("sources").EnumerateArray());
        Assert.Empty(answer.GetProperty("cards").EnumerateArray());
        Assert.Empty(answer.GetProperty("actions").EnumerateArray());
    }
}
