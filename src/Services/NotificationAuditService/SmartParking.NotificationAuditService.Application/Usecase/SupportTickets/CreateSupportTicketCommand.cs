using MediatR;

namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

public sealed record CreateSupportTicketCommand(
    Guid RequesterUserId,
    string RequesterRole,
    string? IdempotencyKey,
    CreateSupportTicketRequestDto Request) : IRequest<SupportTicketDto>;
