using SmartParking.OperationService.Domain.Entities;

namespace SmartParking.OperationService.Application.Reservations;

public sealed record BookingReadResult(
    ReservationRow Reservation,
    Guid? AllocatedSlotId,
    string? AllocationStatus,
    Guid? ParkingSessionId,
    string? CancellationReason = null,
    DateTimeOffset? CancelledAt = null,
    string? PhysicalSessionState = null);
