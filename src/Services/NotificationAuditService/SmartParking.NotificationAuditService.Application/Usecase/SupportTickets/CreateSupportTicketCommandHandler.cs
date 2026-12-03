using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using MediatR;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;
using SmartParking.NotificationAuditService.Domain.Entities;
using SmartParking.NotificationAuditService.Domain.Exceptions;

namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

public sealed class CreateSupportTicketCommandHandler(
    ISupportTicketRepository tickets,
    IUnitOfWork unitOfWork) : IRequestHandler<CreateSupportTicketCommand, SupportTicketDto>
{
    public async Task<SupportTicketDto> Handle(CreateSupportTicketCommand command, CancellationToken ct)
    {
        var key = string.IsNullOrWhiteSpace(command.IdempotencyKey) ? null : command.IdempotencyKey.Trim();
        var payloadHash = ComputePayloadHash(command.Request);
        if (key is not null)
        {
            var existing = await tickets.FindByIdempotencyKeyAsync(command.RequesterUserId, key, ct);
            if (existing is not null)
            {
                if (!string.IsNullOrWhiteSpace(existing.IdempotencyPayloadHash) &&
                    !string.Equals(existing.IdempotencyPayloadHash, payloadHash, StringComparison.Ordinal))
                {
                    throw new NotificationConflictException(
                        "IDEMPOTENCY_PAYLOAD_MISMATCH",
                        "Idempotency key was reused with different support ticket details.");
                }
                return SupportTicketMapper.ToDto(existing, includeMessages: true, isReplayed: true);
            }
        }

        var now = DateTimeOffset.UtcNow;
        var ticketId = Guid.NewGuid();
        var ticketNumber = $"SUP-{now:yyyyMMdd}-{ticketId.ToString("N")[..6].ToUpperInvariant()}";

        var ticket = SupportTicket.Create(
            ticketId,
            ticketNumber,
            command.RequesterUserId,
            command.Request.Category,
            command.Request.Subject,
            command.Request.Description,
            command.Request.Priority,
            command.Request.SiteId,
            command.Request.TenantId,
            key,
            now,
            payloadHash);

        var initialMessage = SupportTicketMessage.Create(
            ticket.Id,
            command.RequesterUserId,
            command.RequesterRole,
            command.Request.Description,
            null,
            now);

        ticket.Messages.Add(initialMessage);
        await tickets.AddAsync(ticket, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return SupportTicketMapper.ToDto(ticket, includeMessages: true);
    }

    private static string ComputePayloadHash(CreateSupportTicketRequestDto req)
    {
        var canonical = JsonSerializer.Serialize(new
        {
            category = req.Category?.Trim().ToUpperInvariant(),
            subject = req.Subject?.Trim(),
            description = req.Description?.Trim(),
            priority = string.IsNullOrWhiteSpace(req.Priority) ? "MEDIUM" : req.Priority.Trim().ToUpperInvariant(),
            req.SiteId,
            req.TenantId
        });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(canonical)));
    }
}
