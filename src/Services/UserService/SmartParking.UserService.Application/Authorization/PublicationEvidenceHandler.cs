using MediatR;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.Common.Interfaces.Services;
using UserService.Application.Common.Models.Exceptions;

namespace UserService.Application.Authorization;

public sealed class PublicationEvidenceHandler(IAccountAuthorizationService authorization, IIdentityWorkflowStore store, IParkingDirectory directory)
    : IRequestHandler<PublicationEvidenceQuery, PublicationEvidence>
{
    public async Task<PublicationEvidence> Handle(PublicationEvidenceQuery request, CancellationToken ct)
    {
        var scope = await authorization.OwnerScopeAsync(ct);
        var decision = await store.FindOwnerApplicationByUserAsync(scope.UserId, ct);
        if (decision is not { Status: "approved", ReviewedAt: not null, ReviewedBy: not null, LotSetupJson: not null } ||
            decision.UserId != scope.UserId || !scope.TenantIds.Contains(decision.Id))
            throw Missing();
        if (request.SiteId != decision.Id)
        {
            var site = await directory.ReadAdditionalSiteAsync(request.SiteId, decision.Id, scope.UserId, decision.ReviewedAt.Value, ct);
            if (site is null || site.Id != request.SiteId || site.TenantId != decision.Id ||
                site.AdditionalSiteLotType is not ("outdoor" or "basement" or "multi_storey"))
                throw Missing();
            return new(site.Id, site.TenantId, site.AdditionalSiteLotType, scope.UserId, decision.ReviewedAt);
        }
        var lotType = decision.LotType switch
        {
            "multi-storey" => "multi_storey",
            "outdoor" or "basement" => decision.LotType,
            _ => throw Missing()
        };
        return new(decision.Id, decision.Id, lotType);
    }
    private static AuthException Missing() => new("RESOURCE_NOT_FOUND", "Publication approval was not found.", 404);
}
