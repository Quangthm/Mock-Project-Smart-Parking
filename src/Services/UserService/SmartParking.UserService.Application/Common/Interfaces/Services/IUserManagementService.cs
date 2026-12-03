using UserService.Application.DTOs;

namespace UserService.Application.Common.Interfaces.Services;

public interface IUserManagementService
{
    Task<ManagedUsersPage> ListAsync(Guid adminId, UserSearchDto query, CancellationToken ct);
    Task<ManagedUserDetail> GetAsync(Guid adminId, Guid id, CancellationToken ct);
    Task<ManagedUserDto> SetStatusAsync(Guid adminId, Guid id, UserStatusActionRequest body,
        string? idempotencyKey, CancellationToken ct);
    Task<ManagedUserDto> SetAccountStatusAsync(Guid adminId, Guid id, Guid accountId,
        AccountStatusActionRequest body, string? idempotencyKey, CancellationToken ct);
}