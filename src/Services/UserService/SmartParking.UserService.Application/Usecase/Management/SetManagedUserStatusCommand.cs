using MediatR;
using UserService.Application.DTOs;

namespace UserService.Application.Usecase.Management;

public sealed record SetManagedUserStatusCommand(Guid UserId, UserStatusActionRequest Body,
    string? IdempotencyKey) : IRequest<ManagedUserDto>;