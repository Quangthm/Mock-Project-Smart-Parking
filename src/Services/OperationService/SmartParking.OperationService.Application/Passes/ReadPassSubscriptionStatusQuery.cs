using MediatR;

namespace SmartParking.OperationService.Application.Passes;

public sealed record ReadPassSubscriptionStatusQuery(Guid RequestId) : IRequest<PassSubscriptionStatus>;
