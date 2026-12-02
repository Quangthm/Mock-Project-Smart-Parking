using MediatR;

namespace SmartParking.OperationService.Application.Passes;

public sealed record ListOwnPassSubscriptionsQuery : IRequest<IReadOnlyList<PassSubscriptionSummary>>;
