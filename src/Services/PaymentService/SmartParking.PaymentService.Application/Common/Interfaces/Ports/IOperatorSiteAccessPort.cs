namespace SmartParking.PaymentService.Application.Common.Interfaces.Ports;

public interface IOperatorSiteAccessPort
{
    Task ValidateOperatorSiteAsync(Guid siteId, Guid expectedTenantId, CancellationToken ct = default);
}
