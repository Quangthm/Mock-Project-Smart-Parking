namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed record FinancialAppealHistoryDto(
    Guid Id,
    Guid ActorId,
    string ActorRole,
    string? FromStatus,
    string ToStatus,
    string Action,
    string? Note,
    DateTimeOffset CreatedAt);
