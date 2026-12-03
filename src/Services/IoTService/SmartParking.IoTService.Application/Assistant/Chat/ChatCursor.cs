using MediatR;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record ChatCursor(Guid AccountId, Guid? ConversationId, int Limit, DateTimeOffset Snapshot,
    DateTimeOffset? Activity, Guid? Id, long UpperSequence, long BeforeSequence, string Role = "driver", bool Trash = false);
