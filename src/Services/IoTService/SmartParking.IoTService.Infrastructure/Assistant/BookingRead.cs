namespace SmartParking.IoTService.Infrastructure.Assistant;

internal sealed record BookingRead(Guid ReservationId, string State, Guid SiteId, DateTimeOffset Start, DateTimeOffset End,
        DateTimeOffset CreatedAt, BookingVehicleRead? Vehicle);
