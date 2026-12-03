using MediatR;

namespace UserService.Application.Authorization;

public sealed record PublicationEvidenceQuery(Guid SiteId) : IRequest<PublicationEvidence>;