using MediatR;
using UserService.Application.DTOs;

namespace UserService.Application.Usecase.IdentityAccess;

public sealed record CreateOperatorCommand(Guid Actor, CreateOperatorDto Body) : IRequest<OperatorDto>;