using MediatR;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Ports;
using SmartParking.NotificationAuditService.Domain.Entities;
using SmartParking.NotificationAuditService.Domain.Enums;
using SmartParking.NotificationAuditService.Domain.Exceptions;

namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

public sealed class UpdateSupportTicketStatusCommandHandler(
    ISupportTicketRepository tickets,
    INotificationRepository notifications,
    INotificationDispatcher dispatcher,
    IUnitOfWork unitOfWork,
    IStaffSupportScopeResolver? staffScope = null) : IRequestHandler<UpdateSupportTicketStatusCommand, SupportTicketDto>
{
    public async Task<SupportTicketDto> Handle(UpdateSupportTicketStatusCommand command, CancellationToken ct)
    {
        var ticket = await tickets.GetByIdWithMessagesAsync(command.TicketId, ct)
            ?? throw new KeyNotFoundException($"Support ticket '{command.TicketId}' not found.");

        if (staffScope is not null)
        {
            var scope = await staffScope.ResolveCurrentStaffScopeAsync(ct);
            StaffTicketAuthorization.EnsureCanAccessTicket(scope, ticket);
        }

        var now = DateTimeOffset.UtcNow;
        try
        {
            ticket.TransitionStatus(command.Status, command.StaffUserId, command.ResolutionNotes, now);
        }
        catch (InvalidOperationException ex)
        {
            throw new NotificationConflictException("INVALID_STATUS_TRANSITION", ex.Message);
        }

        await unitOfWork.SaveChangesAsync(ct);

        var note = DurableNotification.Create(
            "SupportTicketStatusChanged",
            $"support-status:{ticket.Id:N}:{ticket.Status}:{now.ToUnixTimeMilliseconds()}",
            ticket.RequesterId,
            NotificationChannel.IN_APP,
            "SUPPORT_TICKET_STATUS_CHANGED",
            System.Text.Json.JsonSerializer.Serialize(new { ticketId = ticket.Id, ticketNumber = ticket.TicketNumber, status = ticket.Status }),
            title: $"Hồ sơ hỗ trợ {ticket.TicketNumber}: {ticket.Status}",
            message: string.IsNullOrWhiteSpace(ticket.ResolutionNotes)
                ? $"Trạng thái yêu cầu '{ticket.Subject}' đã chuyển sang {ticket.Status}."
                : $"Trạng thái yêu cầu '{ticket.Subject}' đã chuyển sang {ticket.Status}. Ghi chú: {ticket.ResolutionNotes}");
        await notifications.AddAsync(note, ct);
        await unitOfWork.SaveChangesAsync(ct);
        await dispatcher.DispatchAsync(note, ct);

        return SupportTicketMapper.ToDto(ticket, includeMessages: true);
    }
}
