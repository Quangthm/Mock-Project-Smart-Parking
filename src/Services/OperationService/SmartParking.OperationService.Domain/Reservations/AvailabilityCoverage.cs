namespace SmartParking.OperationService.Domain.Reservations;

// Each bit certifies an exhaustive, trusted family for this scope and evaluation window.
[Flags]
public enum AvailabilityCoverage
{
    None = 0,
    PointStock = 1,
    StayStock = 2,
    Visits = 4,
    Admissions = 8,
    Reservations = 16,
    Allocations = 32,
    Quota = 64,
    Operational = Visits | Reservations | Allocations,
    Complete = PointStock | StayStock | Operational | Admissions | Quota
}
