namespace UserService.Application.Common.Interfaces.Persistence;

public interface IAccountIdentityReadRepository
{
    Task<AccountIdentitySnapshot?> GetByAccountIdAsync(Guid accountId, CancellationToken ct);
}
