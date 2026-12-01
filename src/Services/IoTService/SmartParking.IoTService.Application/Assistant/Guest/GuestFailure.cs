using MediatR;

namespace SmartParking.IoTService.Application.Assistant.Guest;

public sealed class GuestFailure(int status, string code) : Exception
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}
