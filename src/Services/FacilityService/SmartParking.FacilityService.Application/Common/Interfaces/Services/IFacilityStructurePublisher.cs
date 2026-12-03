using SmartParking.Contracts.Facility;

namespace SmartParking.FacilityService.Application.Common.Interfaces.Services;

public interface IFacilityStructurePublisher
{
    Task StageChangedAsync(FacilityStructureChangedV1 message, CancellationToken ct = default);
}
