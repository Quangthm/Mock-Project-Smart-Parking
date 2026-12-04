using MediatR;
using SmartParking.FacilityService.Application.Common.Interfaces.Persistence;
using SmartParking.FacilityService.Application.Common.Security;
using SmartParking.FacilityService.Domain;

namespace SmartParking.FacilityService.Application.Common.Synchronization;

public sealed class StructureEditHandlers(
    IParkingStructureRepository repository,
    IOwnerAuthorizer owners,
    ISlotOperatorAuthorizer operators)
    : IRequestHandler<BeginStructureEditCommand, IStructureEditSession>
{
    public Task<IStructureEditSession> Handle(BeginStructureEditCommand command, CancellationToken ct) =>
        BeginEditAsync(command.Owner, command.SiteId, ct, command.OperationId, command.MarkedSlot, command.Reason);

    public async Task<IStructureEditSession> BeginEditAsync(
        OwnerScope owner,
        Guid siteId,
        CancellationToken ct,
        Guid? operationId = null,
        Guid? markedSlot = null,
        string? reason = null)
    {
        if (markedSlot.HasValue && (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 2000))
        {
            throw new StructureException("INVALID_STRUCTURE", "Provide an operational reason (1–2000 characters).");
        }

        await AuthorizeAsync(owner, markedSlot.HasValue ? siteId : null, ct);

        // Owner-local transaction with PhysicalSiteGuard and row locks; no remote Operations acquire.
        var edit = await repository.BeginEditAsync(owner, siteId, operationId, ct);
        return new StructureEditSession(edit, markedSlot, reason);
    }

    private async Task AuthorizeAsync(OwnerScope actor, Guid? operationalSite, CancellationToken ct)
    {
        var allowed = operationalSite is { } site
            ? await operators.IsAuthorizedAsync(actor, site, ct)
            : await owners.IsOwnerAsync(actor, ct);

        if (!allowed)
        {
            throw new StructureException("FORBIDDEN", "Current parking management access is required.");
        }
    }
}
