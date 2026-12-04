using MediatR;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed class ChatFailure(int status, string code) : Exception
{
    public int Status { get; } = status;
    public string Code { get; } = code;
}
