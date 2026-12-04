using MediatR;

namespace SmartParking.IoTService.Application.Assistant.Guest;

public sealed record GuestStatus(bool Enabled, bool GuestFaq, string[] Locales, string ContractVersion = "0.4.1");
