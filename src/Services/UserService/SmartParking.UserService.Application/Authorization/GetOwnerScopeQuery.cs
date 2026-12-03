using MediatR;
using UserService.Application.Common.Interfaces.Services;

namespace UserService.Application.Authorization;

public sealed record GetOwnerScopeQuery() : IRequest<IdentityScope>;