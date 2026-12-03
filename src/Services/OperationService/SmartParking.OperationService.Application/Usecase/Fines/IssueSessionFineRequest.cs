namespace SmartParking.OperationService.Application.Usecase.Fines;

public sealed record IssueSessionFineRequest(
    string FineCode,
    string Reason,
    decimal Amount);
