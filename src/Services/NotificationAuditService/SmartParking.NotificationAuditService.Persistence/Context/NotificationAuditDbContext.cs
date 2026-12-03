using Microsoft.EntityFrameworkCore;
using SmartParking.NotificationAuditService.Domain.Entities;

namespace SmartParking.NotificationAuditService.Persistence.Context;

public class NotificationAuditDbContext : DbContext
{
    public NotificationAuditDbContext(DbContextOptions<NotificationAuditDbContext> options) : base(options)
    {
    }

    public DbSet<NotificationTemplate> NotificationTemplates => Set<NotificationTemplate>();
    public DbSet<DurableNotification> DurableNotifications => Set<DurableNotification>();
    public DbSet<CentralAuditProjection> CentralAuditProjections => Set<CentralAuditProjection>();
    public DbSet<SupportTicket> SupportTickets => Set<SupportTicket>();
    public DbSet<SupportTicketMessage> SupportTicketMessages => Set<SupportTicketMessage>();
    public DbSet<ReportedIssue> ReportedIssues => Set<ReportedIssue>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NotificationAuditDbContext).Assembly);
    }
}
