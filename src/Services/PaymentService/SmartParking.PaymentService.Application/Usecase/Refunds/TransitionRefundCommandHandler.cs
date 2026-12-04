using MediatR;
using SmartParking.PaymentService.Application.Common.Interfaces;
using SmartParking.PaymentService.Application.Common.Interfaces.Persistence;
using SmartParking.PaymentService.Application.Common.Interfaces.Ports;
using SmartParking.PaymentService.Application.Common.Interfaces.Services;
using SmartParking.PaymentService.Application.DTOs.Refunds;
using SmartParking.PaymentService.Domain.Entities;
using SmartParking.PaymentService.Domain.Exceptions;

namespace SmartParking.PaymentService.Application.Usecase.Refunds;

public sealed class TransitionRefundCommandHandler(
    IRefundRequestRepository refunds,
    IRefundNotificationPublisher publisher,
    IUnitOfWork unitOfWork,
    ICurrentActor? currentActor = null,
    IOwnerSiteAccessPort? ownerSiteAccess = null,
    IOperatorSiteAccessPort? operatorSiteAccess = null)
    : IRequestHandler<TransitionRefundCommand, RefundRequestDto>
{
    public async Task<RefundRequestDto> Handle(TransitionRefundCommand command, CancellationToken ct)
    {
        var refund = await refunds.GetByIdAsync(command.RefundId, ct)
            ?? throw new PaymentDomainException("REFUND_NOT_FOUND", $"Refund '{command.RefundId}' not found.");

        await AuthorizeScopeAsync(refund, command.IsOwner, ct);

        var now = DateTimeOffset.UtcNow;
        try
        {
            refund.TransitionTo(command.Status, command.ActorId, command.IsOwner, now);
        }
        catch (InvalidOperationException ex)
        {
            throw new PaymentDomainException("INVALID_REFUND_TRANSITION", ex.Message);
        }

        refunds.Update(refund);
        await unitOfWork.SaveChangesAsync(ct);

        await publisher.PublishRefundStatusChangedAsync(
            refund.Id,
            refund.TenantId,
            refund.PaymentOrderId,
            refund.SourceReferenceType,
            refund.SourceReferenceId,
            refund.Status,
            refund.Amount,
            refund.PaymentOrder?.AccountId,
            now,
            ct);

        return RefundMapper.ToDto(refund);
    }

    private async Task AuthorizeScopeAsync(RefundRequest refund, bool isOwner, CancellationToken ct)
    {
        if (currentActor is null || currentActor.IsInternalService)
            return;

        if (!currentActor.IsAuthenticated)
            throw new PaymentDomainException(PaymentDomainException.Unauthorized, "Authentication is required.");

        if (isOwner)
        {
            var siteId = refund.PaymentOrder?.SiteId ?? Guid.Empty;
            if (ownerSiteAccess is not null && siteId != Guid.Empty)
            {
                var scope = await ownerSiteAccess.ValidateOwnerSiteAsync(siteId, ct);
                if (scope.TenantId != refund.TenantId)
                    throw new PaymentDomainException(PaymentDomainException.CrossTenantAccessDenied, "You cannot manage refunds outside your tenant.");
                return;
            }

            if (!currentActor.TenantId.HasValue || currentActor.TenantId == Guid.Empty || currentActor.TenantId != refund.TenantId)
                throw new PaymentDomainException(PaymentDomainException.CrossTenantAccessDenied, "You cannot manage refunds outside your tenant.");
            return;
        }

        if (string.Equals(currentActor.Role, "PLATFORM_ADMIN", StringComparison.OrdinalIgnoreCase))
            return;

        if (string.Equals(currentActor.Role, "ADMIN", StringComparison.OrdinalIgnoreCase))
        {
            if (currentActor.TenantId.HasValue && currentActor.TenantId != Guid.Empty && currentActor.TenantId != refund.TenantId)
                throw new PaymentDomainException(PaymentDomainException.CrossTenantAccessDenied, "An administrator cannot transition refunds belonging to another tenant.");
            return;
        }

        // Operator: enforce verified UserService site/tenant assignment when port is available, else actor claim scope.
        var orderSiteId = refund.PaymentOrder?.SiteId ?? Guid.Empty;
        if (operatorSiteAccess is not null && orderSiteId != Guid.Empty)
        {
            await operatorSiteAccess.ValidateOperatorSiteAsync(orderSiteId, refund.TenantId, ct);
            return;
        }

        if (currentActor.TenantId.HasValue && currentActor.TenantId != Guid.Empty && currentActor.TenantId != refund.TenantId)
            throw new PaymentDomainException(PaymentDomainException.CrossTenantAccessDenied, "An operator cannot transition refunds belonging to another tenant.");

        if (!currentActor.SiteId.HasValue || currentActor.SiteId == Guid.Empty ||
            (orderSiteId != Guid.Empty && currentActor.SiteId != orderSiteId))
        {
            throw new PaymentDomainException(PaymentDomainException.OperatorSiteMismatch, "An operator cannot transition refunds outside their assigned parking site.");
        }
    }
}
