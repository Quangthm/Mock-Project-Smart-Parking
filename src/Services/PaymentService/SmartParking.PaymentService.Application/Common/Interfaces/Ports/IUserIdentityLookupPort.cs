namespace SmartParking.PaymentService.Application.Common.Interfaces.Ports;

public interface IUserIdentityLookupPort
{
    Task<UserIdentityInfo?> GetByAccountIdAsync(Guid accountId, CancellationToken cancellationToken = default);
}
