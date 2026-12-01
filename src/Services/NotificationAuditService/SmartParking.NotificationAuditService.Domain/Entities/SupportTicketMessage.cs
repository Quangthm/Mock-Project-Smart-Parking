namespace SmartParking.NotificationAuditService.Domain.Entities;

public class SupportTicketMessage
{
    private SupportTicketMessage() { }

    public Guid Id { get; private set; }
    public Guid TicketId { get; private set; }
    public Guid SenderId { get; private set; }
    public string SenderRole { get; private set; } = string.Empty;
    public string Message { get; private set; } = string.Empty;
    public string? Attachments { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    public SupportTicket? Ticket { get; private set; }

    public static SupportTicketMessage Create(
        Guid ticketId,
        Guid senderId,
        string senderRole,
        string message,
        string? attachmentsJson,
        DateTimeOffset now)
    {
        if (ticketId == Guid.Empty) throw new ArgumentException("Ticket ID is required.", nameof(ticketId));
        if (senderId == Guid.Empty) throw new ArgumentException("Sender ID is required.", nameof(senderId));
        if (string.IsNullOrWhiteSpace(message)) throw new ArgumentException("Message is required.", nameof(message));

        return new SupportTicketMessage
        {
            Id = Guid.NewGuid(),
            TicketId = ticketId,
            SenderId = senderId,
            SenderRole = string.IsNullOrWhiteSpace(senderRole) ? "DRIVER" : senderRole.Trim().ToUpperInvariant(),
            Message = message.Trim(),
            Attachments = string.IsNullOrWhiteSpace(attachmentsJson) ? null : attachmentsJson,
            CreatedAt = now
        };
    }
}
