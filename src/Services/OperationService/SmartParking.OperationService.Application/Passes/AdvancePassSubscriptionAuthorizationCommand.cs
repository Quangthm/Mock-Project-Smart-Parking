using MediatR;

namespace SmartParking.OperationService.Application.Passes;

public sealed record AdvancePassSubscriptionAuthorizationCommand(Guid RequestId) : IRequest;
