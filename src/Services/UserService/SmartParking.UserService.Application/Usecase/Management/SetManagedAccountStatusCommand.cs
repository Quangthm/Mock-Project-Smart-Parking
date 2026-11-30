using MediatR;
using UserService.Application.DTOs;

namespace UserService.Application.Usecase.Management;

public sealed record SetManagedAccountStatusCommand(Guid UserId, Guid AccountId,
    AccountStatusActionRequest Body, string? IdempotencyKey) : IRequest<ManagedUserDto>;