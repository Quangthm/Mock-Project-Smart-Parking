namespace SmartParking.OperationService.Application.Common.Interfaces.Services;

public interface ISiteSlotStatusReader
{
    Task<IReadOnlyList<SiteSlotSnapshot>> ReadSiteSlotsAsync(Guid siteId, CancellationToken ct);
}
