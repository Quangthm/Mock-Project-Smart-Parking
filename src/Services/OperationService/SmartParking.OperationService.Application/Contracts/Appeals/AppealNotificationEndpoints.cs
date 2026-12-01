namespace SmartParking.OperationService.Application.Contracts.Appeals;

public static class AppealNotificationEndpoints
{
    public const string AppealStatusChangedExchange = "smartpark.operations.appeal-status-changed.v1";
    public const string RefundStatusChangedExchange = "smartpark.payment.refund-status-changed.v1";
    public const string OperationsRefundSyncQueue = "smartpark-operation-refund-status-changed-v1";
}
