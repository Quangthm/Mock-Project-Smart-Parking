using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text.Json;
using MediatR;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SmartParking.IoTService.Application.Assistant;
using SmartParking.IoTService.Application.Assistant.Chat;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Persistence;

namespace SmartParking.IoTService.API.Http;

public sealed class ChatCursors(IDataProtectionProvider protection) : IChatCursors
{
    private readonly IDataProtector protector = protection.CreateProtector("SmartPark.Assistant.Chat.Cursor.v1");
    public string Encode(ChatCursor cursor) => protector.Protect(JsonSerializer.Serialize(cursor));
    public ChatCursor Decode(string cursor)
    {
        if (string.IsNullOrWhiteSpace(cursor) || cursor.Length > 2048) throw new ChatFailure(400, "INVALID_CURSOR");
        try { return JsonSerializer.Deserialize<ChatCursor>(protector.Unprotect(cursor)) ?? throw new ChatFailure(400, "INVALID_CURSOR"); }
        catch (Exception ex) when (ex is CryptographicException or JsonException or FormatException) { throw new ChatFailure(400, "INVALID_CURSOR"); }
    }
}
