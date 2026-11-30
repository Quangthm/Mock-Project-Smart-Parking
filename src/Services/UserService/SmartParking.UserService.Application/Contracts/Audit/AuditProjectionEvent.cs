using UserService.Application.Common.Interfaces.MessageBroker;

namespace SmartParking.NotificationAuditService.Application.Contracts.Audit;

/// <summary>
/// Contract copy published by UserService. MassTransit matches messages by CLR full name,
/// so this must stay identical to the NotificationAuditService contract.
/// </summary>
public record AuditProjectionEvent : IIntegrationEventMessage
{
    public Guid EventId { get; init; }
    public string OriginatingService { get; init; } = string.Empty;
    public Guid ActorId { get; init; }
    public string ActorRole { get; init; } = string.Empty;
    public string Action { get; init; } = string.Empty;
    public string ResourceType { get; init; } = string.Empty;
    public Guid ResourceId { get; init; }
    public string Details { get; init; } = "{}";
    public DateTimeOffset OccurredAt { get; init; }
    public string? CorrelationId { get; init; }
}