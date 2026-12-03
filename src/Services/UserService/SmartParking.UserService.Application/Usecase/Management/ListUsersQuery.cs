using MediatR;
using UserService.Application.DTOs;

namespace UserService.Application.Usecase.Management;

public sealed record ListUsersQuery(UserSearchDto Filter) : IRequest<ManagedUsersPage>;