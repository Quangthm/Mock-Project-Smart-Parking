using MediatR;

namespace SmartParking.IoTService.Application.Assistant.Guest;

public sealed record PublicKnowledge(string Version, string Fingerprint, IReadOnlyList<PublicArticle> Articles);
