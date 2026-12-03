using SmartParking.FacilityService.Domain;

namespace SmartParking.FacilityService.Application.Common.Interfaces.Persistence;

// Application owns the use case; Persistence owns this short local transaction.
// Disposing an edit without committing rolls it back.
public interface IParkingStructureEdit : IAsyncDisposable
{
    ParkingStructure Structure { get; }
    Task CommitAsync(Guid? markedSlot, string? reason, CancellationToken cancellationToken);
}
