using MediatR;
using SmartParking.IoTService.Application.Assistant.Authorization;
using SmartParking.IoTService.Application.Assistant.Guest;

namespace SmartParking.IoTService.Application.Assistant.Chat;

public sealed record ChatOptions(bool ReleaseEnabled = false, int GenerationMilliseconds = 20000, int DeadlineMilliseconds = 25000);
