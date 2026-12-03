using MediatR;

namespace SmartParking.OperationService.Application.Usecase.ReservationGate;

public sealed record SimulatePaidGateDepartureCommand(
    Guid TenantId, Guid SiteId, string ReferenceType, Guid ReferenceId, Guid PaymentOrderId, DateTimeOffset OccurredAt) : IRequest;
