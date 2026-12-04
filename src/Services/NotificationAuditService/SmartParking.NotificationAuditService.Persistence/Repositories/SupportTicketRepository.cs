using Microsoft.EntityFrameworkCore;
using SmartParking.NotificationAuditService.Application.Common.Interfaces.Persistence;
using SmartParking.NotificationAuditService.Domain.Entities;
using SmartParking.NotificationAuditService.Persistence.Context;

namespace SmartParking.NotificationAuditService.Persistence.Repositories;

public sealed class SupportTicketRepository(NotificationAuditDbContext db) : ISupportTicketRepository
{
    public Task<SupportTicket?> GetByIdWithMessagesAsync(Guid id, CancellationToken ct = default) =>
        db.SupportTickets
            .Include(t => t.Messages.OrderBy(m => m.CreatedAt))
            .FirstOrDefaultAsync(t => t.Id == id, ct);

    public Task<SupportTicket?> FindByIdempotencyKeyAsync(Guid requesterId, string idempotencyKey, CancellationToken ct = default) =>
        db.SupportTickets
            .Include(t => t.Messages.OrderBy(m => m.CreatedAt))
            .FirstOrDefaultAsync(t => t.RequesterId == requesterId && t.IdempotencyKey == idempotencyKey, ct);

    public async Task<IReadOnlyList<SupportTicket>> ListByRequesterAsync(Guid requesterId, string? status, CancellationToken ct = default)
    {
        var query = db.SupportTickets
            .AsNoTracking()
            .Where(t => t.RequesterId == requesterId);
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(t => t.Status == status.Trim().ToUpperInvariant());
        return await query.OrderByDescending(t => t.UpdatedAt).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<SupportTicket>> ListForStaffAsync(string? status, string? category, Guid? siteId, CancellationToken ct = default)
    {
        var query = db.SupportTickets.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status))
            query = query.Where(t => t.Status == status.Trim().ToUpperInvariant());
        if (!string.IsNullOrWhiteSpace(category))
            query = query.Where(t => t.Category == category.Trim().ToUpperInvariant());
        if (siteId.HasValue)
            query = query.Where(t => t.SiteId == siteId.Value);
        return await query.OrderByDescending(t => t.UpdatedAt).ToListAsync(ct);
    }

    public async Task AddAsync(SupportTicket ticket, CancellationToken ct = default) =>
        await db.SupportTickets.AddAsync(ticket, ct);

    public async Task AddMessageAsync(SupportTicketMessage message, CancellationToken ct = default) =>
        await db.SupportTicketMessages.AddAsync(message, ct);
}
