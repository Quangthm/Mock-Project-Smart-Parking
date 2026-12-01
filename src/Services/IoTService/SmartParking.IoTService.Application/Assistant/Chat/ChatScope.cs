using MediatR;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Chat;

public readonly record struct ChatScope(Guid AccountId, string Role)
{
    public static bool Supports(string role) => role is "driver" or "admin" or "owner";
    public static ChatScope From(CurrentActor actor) => new(actor.AccountId, actor.Role);
}
