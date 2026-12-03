using MediatR;

namespace SmartParking.OperationService.Application.Usecase.ReservationGate;

public sealed record FindActiveParkingSessionByPlateQuery(Guid SiteId, string Plate) : IRequest<Guid>;
