using MediatR;
using UserService.Application.DTOs;

namespace UserService.Application.Usecase.IdentityAccess;

public sealed record ReissueOperatorInvitationCommand(Guid Actor, Guid OperatorId) : IRequest<ChallengeResult>;