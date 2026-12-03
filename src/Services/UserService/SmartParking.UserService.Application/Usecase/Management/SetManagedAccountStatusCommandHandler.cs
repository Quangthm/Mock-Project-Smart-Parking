using MediatR;
using UserService.Application.Common.Interfaces.Services;
using UserService.Application.DTOs;

namespace UserService.Application.Usecase.Management;

public sealed class SetManagedAccountStatusCommandHandler(IUserManagementService users,
    ICurrentAccessService current, IAccountAuthorizationService authorization)
    : IRequestHandler<SetManagedAccountStatusCommand, ManagedUserDto>
{
    private async Task<Guid> RequireAdminAsync(CancellationToken ct)
    {
        var id = (await current.RequireAsync(ct)).User.Id!.Value;
        await authorization.RequireAdminAsync(id, false, ct);
        return id;
    }

    public async Task<ManagedUserDto> Handle(SetManagedAccountStatusCommand request, CancellationToken ct) =>
        await users.SetAccountStatusAsync(await RequireAdminAsync(ct), request.UserId, request.AccountId,
            request.Body, request.IdempotencyKey, ct);
}