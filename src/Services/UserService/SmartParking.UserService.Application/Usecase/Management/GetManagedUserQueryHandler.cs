using MediatR;
using UserService.Application.Common.Interfaces.Services;
using UserService.Application.DTOs;

namespace UserService.Application.Usecase.Management;

public sealed class GetManagedUserQueryHandler(IUserManagementService users, ICurrentAccessService current,
    IAccountAuthorizationService authorization) : IRequestHandler<GetManagedUserQuery, ManagedUserDetail>
{
    private async Task<Guid> RequireAdminAsync(CancellationToken ct)
    {
        var id = (await current.RequireAsync(ct)).User.Id!.Value;
        await authorization.RequireAdminAsync(id, false, ct);
        return id;
    }

    public async Task<ManagedUserDetail> Handle(GetManagedUserQuery request, CancellationToken ct) =>
        await users.GetAsync(await RequireAdminAsync(ct), request.UserId, ct);
}