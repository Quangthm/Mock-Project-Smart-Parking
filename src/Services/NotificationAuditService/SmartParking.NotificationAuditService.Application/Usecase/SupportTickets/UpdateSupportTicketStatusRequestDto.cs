namespace SmartParking.NotificationAuditService.Application.Usecase.SupportTickets;

public sealed record UpdateSupportTicketStatusRequestDto(
    string Status,
    string? ResolutionNotes = null);
