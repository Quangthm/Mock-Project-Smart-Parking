using MediatR;

namespace SmartParking.IoTService.Application.Assistant.Guest;

public sealed record GuestOptions(bool ReleaseEnabled = false, int TimeoutMilliseconds = 20000);
