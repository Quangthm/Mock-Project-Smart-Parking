using MediatR;
using UserService.Application.Common.Interfaces.Services;
using UserService.Application.DTOs;

namespace UserService.Application.Usecase.Management;

public sealed class ListUsersQueryHandler(IUserManagementService users, ICurrentAccessService current,
    IAccountAuthorizationService authorization) : IRequestHandler<ListUsersQuery, ManagedUsersPage>
{
    private async Task<Guid> RequireAdminAsync(CancellationToken ct)
    {
        var id = (await current.RequireAsync(ct)).User.Id!.Value;
        await authorization.RequireAdminAsync(id, false, ct);
        return id;
    }

    public async Task<ManagedUsersPage> Handle(ListUsersQuery request, CancellationToken ct) =>
        await users.ListAsync(await RequireAdminAsync(ct), request.Filter, ct);
}