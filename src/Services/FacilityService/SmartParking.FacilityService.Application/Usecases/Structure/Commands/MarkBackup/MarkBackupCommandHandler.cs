using MediatR;
using Microsoft.Extensions.Logging;
using SmartParking.FacilityService.Application.Common.Interfaces.Persistence;
using SmartParking.FacilityService.Application.Common.Security;

namespace SmartParking.FacilityService.Application.Usecases.Structure.Commands.MarkBackup;

public sealed class MarkBackupCommandHandler(
    IOwnerScopeResolver scopeResolver,
    IMediator mediator,
    ILogger<MarkBackupCommandHandler> logger)
    : IRequestHandler<MarkBackupCommand>
{
    public async Task Handle(MarkBackupCommand request, CancellationToken ct)
    {
        logger.LogInformation("Marking backup for slot {SlotId} in site {SiteId} (Active: {Active})",
            request.SlotId, request.SiteId, request.Active);
        // Structural backup marking is authorized by owned lot/tenant scope.
        var owner = await scopeResolver.ResolveAsync(request.TenantId, ct);
        await using var session = await mediator.Send(new BeginStructureEditCommand(owner, request.SiteId), ct);
        session.Structure.MarkBackup(request.SlotId, request.Active);
        await session.CommitAsync(ct);
    }
}
