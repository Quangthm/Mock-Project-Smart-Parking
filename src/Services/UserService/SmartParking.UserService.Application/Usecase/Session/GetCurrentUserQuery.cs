using MediatR;
using UserService.Application.DTOs;

namespace UserService.Application.Usecase.Session;

public sealed record GetCurrentUserQuery(Guid UserId) : IRequest<UserInfoDto?>;