using MediatR;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record Conversation(Guid Id, string Title, string Locale, long Revision, DateTimeOffset CreatedAt,
    DateTimeOffset? LastMessageAt, DateTimeOffset? ExpiresAt, DateTimeOffset? DeletedAt = null);
