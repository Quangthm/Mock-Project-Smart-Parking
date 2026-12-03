using SmartParking.FacilityService.Domain;

namespace SmartParking.FacilityService.Application.Common.Interfaces.Persistence;

public sealed record CommitmentSnapshot(
    Guid[] ProtectedSlots,
    bool HasLiveCommitments,
    CapacityClaim[]? Capacities = null, Guid[]? OccupiedSlots = null);

public sealed record PoolCapacity(Guid? UnitId, string VehicleType, int Capacity, int Backup = 0);

public sealed record StructureOutcome(
    bool SiteActive, Guid[] RemovedSlots, Guid[] RemovedUnits, PoolCapacity[] Capacities);

// Read-only commitments snapshot contract retained while GetOperatorLayoutQueryHandler
// still queries Operations snapshot. 2PC Acquire/Release/ForceRelease methods are removed.
public interface IStructureCommitments
{
    Task<CommitmentSnapshot> ReadSnapshotAsync(Guid tenantId, Guid siteId, CancellationToken cancellationToken);
}
