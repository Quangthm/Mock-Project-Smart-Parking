namespace SmartParking.NotificationAuditService.Application.Common.Interfaces.Ports;

public interface IUserIdentityLookupPort
{
    Task<UserIdentityInfo?> GetByAccountIdAsync(Guid accountId, CancellationToken cancellationToken = default);
}
