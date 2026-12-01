namespace SmartParking.OperationService.Application.Passes;

public sealed record PassVehicleBinding(
    Guid? VehicleId,
    Guid? AccountId,
    string State,
    string? VehicleType,
    string? CanonicalPlate,
    long? Revision);

public interface IPassVehicleOwner
{
    Task<PassVehicleBinding> ResolveForPassAsync(Guid accountId, Guid vehicleId, CancellationToken ct);
}
