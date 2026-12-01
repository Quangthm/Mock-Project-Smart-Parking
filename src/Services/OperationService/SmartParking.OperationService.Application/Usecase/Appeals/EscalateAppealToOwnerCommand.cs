using MediatR;

namespace SmartParking.OperationService.Application.Usecase.Appeals;

public sealed record EscalateAppealToOwnerCommand(Guid SiteId, Guid AppealId, string? Note) : IRequest<FinancialAppealDto>;
