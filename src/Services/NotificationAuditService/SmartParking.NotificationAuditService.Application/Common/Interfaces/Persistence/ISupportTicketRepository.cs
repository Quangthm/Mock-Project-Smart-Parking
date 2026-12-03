using SmartParking.NotificationAuditService.Domain.Entities;

namespace SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;

public interface ISupportTicketRepository
{
    Task<SupportTicket?> GetByIdWithMessagesAsync(Guid id, CancellationToken ct = default);
    Task<SupportTicket?> FindByIdempotencyKeyAsync(Guid requesterId, string idempotencyKey, CancellationToken ct = default);
    Task<IReadOnlyList<SupportTicket>> ListByRequesterAsync(Guid requesterId, string? status, CancellationToken ct = default);
    Task<IReadOnlyList<SupportTicket>> ListForStaffAsync(string? status, string? category, Guid? siteId, CancellationToken ct = default);
    Task AddAsync(SupportTicket ticket, CancellationToken ct = default);
    Task AddMessageAsync(SupportTicketMessage message, CancellationToken ct = default);
}
