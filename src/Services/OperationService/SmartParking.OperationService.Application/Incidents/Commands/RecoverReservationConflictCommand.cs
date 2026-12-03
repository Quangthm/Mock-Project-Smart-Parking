using MediatR;
using SmartParking.OperationService.Application.Incidents.DTOs;

namespace SmartParking.OperationService.Application.Incidents.Commands;

public sealed record RecoverReservationConflictCommand(
    Guid SiteId,
    Guid ReservationId,
    string? IdempotencyKey,
    RecoverReservationConflictRequest Request) : IRequest<ConflictRecoveryRecordDto>;
