namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

public sealed record CreateSupportTicketRequestDto(
    string Category,
    string Subject,
    string Description,
    string Priority = "MEDIUM",
    Guid? SiteId = null,
    Guid? TenantId = null);
