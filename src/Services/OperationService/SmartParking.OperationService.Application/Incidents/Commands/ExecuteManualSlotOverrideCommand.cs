using MediatR;
using SmartParking.OperationService.Application.Incidents.DTOs;

namespace SmartParking.OperationService.Application.Incidents.Commands;

public sealed record ExecuteManualSlotOverrideCommand(
    Guid SiteId,
    string? IdempotencyKey,
    ExecuteManualSlotOverrideRequest Request) : IRequest<SlotOverrideAuditDto>;
