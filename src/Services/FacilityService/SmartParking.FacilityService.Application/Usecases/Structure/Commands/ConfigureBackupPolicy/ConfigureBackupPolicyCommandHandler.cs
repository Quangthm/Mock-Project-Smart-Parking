using MediatR;
using Microsoft.Extensions.Logging;
using SmartParking.FacilityService.Application.Common.Interfaces.Persistence;
using SmartParking.FacilityService.Application.Common.Security;
using SmartParking.FacilityService.Domain;

namespace SmartParking.FacilityService.Application.Usecases.Structure.Commands.ConfigureBackupPolicy;

public sealed class ConfigureBackupPolicyCommandHandler(
    IOwnerScopeResolver scopeResolver,
    IMediator mediator,
    ILogger<ConfigureBackupPolicyCommandHandler> logger)
    : IRequestHandler<ConfigureBackupPolicyCommand>
{
    public async Task Handle(ConfigureBackupPolicyCommand request, CancellationToken ct)
    {
        logger.LogInformation("Configuring backup policy for unit {UnitId} in site {SiteId}", request.UnitId, request.SiteId);
        // Owner structure configuration is authorized by owned lot/tenant scope.
        var owner = await scopeResolver.ResolveAsync(request.TenantId, ct);
        await using var session = await mediator.Send(new BeginStructureEditCommand(owner, request.SiteId), ct);
        session.Structure.ConfigureBackup(
            request.UnitId == Guid.Empty ? null : request.UnitId,
            request.VehicleType ?? throw new StructureException("INVALID_STRUCTURE", "Vehicle type is required."),
            request.Capacity);
        await session.CommitAsync(ct);
    }
}
