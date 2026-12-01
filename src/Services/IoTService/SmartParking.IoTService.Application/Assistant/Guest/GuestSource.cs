using MediatR;

namespace SmartParking.IoTService.Application.Assistant.Guest;

public sealed record GuestSource(string ArticleId, string Version, string Locale, string Title, string Excerpt, string Status = "active");
