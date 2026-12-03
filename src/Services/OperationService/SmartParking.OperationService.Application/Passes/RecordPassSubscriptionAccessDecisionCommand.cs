using MediatR;
using SmartParking.Contracts.AccountAccess;

namespace SmartParking.OperationService.Application.Passes;

public sealed record RecordPassSubscriptionAccessDecisionCommand(AccountAccessDecisionV1 Decision) : IRequest;
