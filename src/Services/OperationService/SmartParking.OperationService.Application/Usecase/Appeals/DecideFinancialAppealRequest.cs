namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed record DecideFinancialAppealRequest(
    string Decision,
    decimal? ApprovedAdjustmentAmount,
    string DecisionNote);
