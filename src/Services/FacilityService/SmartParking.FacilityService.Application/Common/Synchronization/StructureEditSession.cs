using SmartParking.FacilityService.Application.Common.Interfaces.Persistence;
using SmartParking.FacilityService.Domain;

namespace SmartParking.FacilityService.Application.Common.Synchronization;

internal sealed class StructureEditSession : IStructureEditSession
{
    private readonly IParkingStructureEdit _edit;
    private readonly Guid? _markedSlot;
    private readonly string? _reason;
    private bool _committed;
    private bool _disposed;

    public StructureEditSession(
        IParkingStructureEdit edit,
        Guid? markedSlot,
        string? reason)
    {
        _edit = edit;
        _markedSlot = markedSlot;
        _reason = reason;
        Structure = edit.Structure;
    }

    public ParkingStructure Structure { get; }

    public async Task CommitAsync(CancellationToken ct)
    {
        if (_committed) throw new InvalidOperationException("Session has already been committed.");
        if (_disposed) throw new ObjectDisposedException(nameof(StructureEditSession));

        Structure.ValidateCapacity();
        await _edit.CommitAsync(_markedSlot, _reason?.Trim(), ct);
        _committed = true;
        await _edit.DisposeAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;

        if (!_committed)
        {
            try
            {
                await _edit.DisposeAsync();
            }
            catch
            {
            }
        }
    }
}
