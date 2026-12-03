namespace SmartParking.OperationService.Application.Usecase.Fines;

public sealed record SessionFineDto(
    Guid FineId,
    Guid SessionId,
    Guid SiteId,
    Guid? AccountId,
    string FineCode,
    string Reason,
    decimal OriginalAmount,
    decimal AdjustedAmount,
    string Status,
    Guid IssuedBy,
    DateTimeOffset IssuedAt);
