using MediatR;

namespace SmartParking.OperationService.Application.Passes;

public sealed record PreparePassPurchaseCommand(
    Guid SiteId,
    Guid VehicleId,
    Guid PlanId,
    int PlanRevision,
    Guid FinancialTermId,
    int FinancialTermRevision,
    string ProductType,
    string VehicleType,
    Guid IdempotencyKey,
    bool DemoPurchase = false) : IRequest<PreparePassPurchaseResult>;
