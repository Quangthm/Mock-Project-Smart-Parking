using MediatR;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Ports;
using SmartParking.NotificationAuditService.Domain.Entities;
using SmartParking.NotificationAuditService.Domain.Enums;
using SmartParking.NotificationAuditService.Domain.Exceptions;

namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

public sealed class AddSupportTicketMessageCommandHandler(
    ISupportTicketRepository tickets,
    INotificationRepository notifications,
    INotificationDispatcher dispatcher,
    IUnitOfWork unitOfWork,
    IStaffSupportScopeResolver? staffScope = null) : IRequestHandler<AddSupportTicketMessageCommand, SupportTicketDto>
{
    public async Task<SupportTicketDto> Handle(AddSupportTicketMessageCommand command, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(command.Message))
            throw new NotificationDomainException("Support message cannot be empty.");

        var ticket = await tickets.GetByIdWithMessagesAsync(command.TicketId, ct)
            ?? throw new KeyNotFoundException($"Support ticket '{command.TicketId}' not found.");

        if (!command.IsStaff && ticket.RequesterId != command.SenderId)
            throw new NotificationForbiddenException("You do not have permission to reply to this support ticket.");

        if (command.IsStaff && staffScope is not null)
        {
            var scope = await staffScope.ResolveCurrentStaffScopeAsync(ct);
            StaffTicketAuthorization.EnsureCanAccessTicket(scope, ticket);
        }

        if (ticket.Status == SupportTicket.StatusClosed)
            throw new NotificationConflictException("TICKET_CLOSED", "Cannot post messages to a closed support ticket.");

        var now = DateTimeOffset.UtcNow;
        var entry = SupportTicketMessage.Create(
            ticket.Id,
            command.SenderId,
            command.SenderRole,
            command.Message,
            null,
            now);

        ticket.Touch(now);
        await tickets.AddMessageAsync(entry, ct);
        await unitOfWork.SaveChangesAsync(ct);

        if (command.IsStaff && ticket.RequesterId != Guid.Empty)
        {
            var note = DurableNotification.Create(
                "SupportTicketReplied",
                $"support-reply:{entry.Id:N}",
                ticket.RequesterId,
                NotificationChannel.IN_APP,
                "SUPPORT_TICKET_UPDATED",
                System.Text.Json.JsonSerializer.Serialize(new { ticketId = ticket.Id, ticketNumber = ticket.TicketNumber, status = ticket.Status }),
                title: $"Cập nhật hỗ trợ {ticket.TicketNumber}",
                message: $"Nhân viên hỗ trợ đã phản hồi hồ sơ '{ticket.Subject}'.");
            await notifications.AddAsync(note, ct);
            await unitOfWork.SaveChangesAsync(ct);
            await dispatcher.DispatchAsync(note, ct);
        }

        var refreshed = await tickets.GetByIdWithMessagesAsync(ticket.Id, ct) ?? ticket;
        return SupportTicketMapper.ToDto(refreshed, includeMessages: true);
    }
}
