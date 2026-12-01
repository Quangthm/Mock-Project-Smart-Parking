using MediatR;

namespace SmartParking.IoTService.Application.Assistant.Guest;

public sealed record PublicArticle(string Id, string TitleVi, string TitleEn, string Vi, string En, string[] Sources,
    string? SourceLocale = null, IReadOnlyList<string>? SearchTerms = null);
