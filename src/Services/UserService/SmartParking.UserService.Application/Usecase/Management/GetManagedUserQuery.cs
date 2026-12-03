using MediatR;
using UserService.Application.DTOs;

namespace UserService.Application.Usecase.Management;

public sealed record GetManagedUserQuery(Guid UserId) : IRequest<ManagedUserDetail>;