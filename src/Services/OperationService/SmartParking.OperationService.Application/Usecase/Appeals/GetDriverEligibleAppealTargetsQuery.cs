using MediatR;

namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed record GetDriverEligibleAppealTargetsQuery : IRequest<IReadOnlyList<EligibleAppealTargetDto>>;
