using MediatR;

namespace SmartParking.IoTService.Application.Assistant.Guest;

public sealed record GetGuestStatus : IRequest<GuestStatus>;
