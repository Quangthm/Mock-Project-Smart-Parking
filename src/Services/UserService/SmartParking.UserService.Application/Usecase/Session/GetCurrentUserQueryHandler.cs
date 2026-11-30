using MediatR;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.DTOs;
using UserService.Application.Services;

namespace UserService.Application.Usecase.Session;

public sealed class GetCurrentUserQueryHandler(IUnitOfWork unitOfWork, TimeProvider clock)
    : IRequestHandler<GetCurrentUserQuery, UserInfoDto?>
{
    public async Task<UserInfoDto?> Handle(GetCurrentUserQuery request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var user = await unitOfWork.UserRepository.GetByIdWithRolesAsync(request.UserId, cancellationToken);
        if (user is null || !user.IsEligibleForAccess(clock.GetUtcNow())
            || AccountRolePolicy.CurrentRole(user) is null)
            return null;

        return new UserInfoDto
        {
            UserId = user.Id!.Value,
            FullName = user.FullName,
            Email = user.Email ?? string.Empty,
            Role = AccountRolePolicy.CurrentRole(user)!
        };
    }
}