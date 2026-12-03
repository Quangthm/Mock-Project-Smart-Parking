using MediatR;
using UserService.Application.Common.Interfaces.Services;
using UserService.Application.DTOs;

namespace UserService.Application.Usecase.Management;

public sealed class SetManagedUserStatusCommandHandler(IUserManagementService users, ICurrentAccessService current,
    IAccountAuthorizationService authorization) : IRequestHandler<SetManagedUserStatusCommand, ManagedUserDto>
{
    private async Task<Guid> RequireAdminAsync(CancellationToken ct)
    {
        var id = (await current.RequireAsync(ct)).User.Id!.Value;
        await authorization.RequireAdminAsync(id, false, ct);
        return id;
    }

    public async Task<ManagedUserDto> Handle(SetManagedUserStatusCommand request, CancellationToken ct) =>
        await users.SetStatusAsync(await RequireAdminAsync(ct), request.UserId, request.Body,
            request.IdempotencyKey, ct);
}