using MediatR;
using UserService.Application.DTOs;

namespace UserService.Application.Usecase.Session;

public sealed record RefreshCommand(string? RefreshToken) : IRequest<UserSessionDto>;