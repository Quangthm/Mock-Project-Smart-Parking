using SmartParking.IoTService.Application.Assistant.Knowledge;

namespace SmartParking.IoTService.Infrastructure.Assistant.Knowledge;

public sealed record DemoGroundedOptions(string KnowledgeDirectory, string Provider, string Model, string ApiKey,
    IReadOnlyList<GroundedSource>? PublicSources = null, string? Locale = null, string? SourceLocale = null,
    string? PresentationInstruction = null);
