namespace SmartParking.OperationService.Application.Passes;

public sealed record PassRegisteredVehicle(
    Guid VehicleId,
    string CanonicalPlate,
    string VehicleType);
