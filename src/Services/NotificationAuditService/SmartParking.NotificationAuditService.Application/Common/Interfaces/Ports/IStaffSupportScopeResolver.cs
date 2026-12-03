namespace SmartParking.NotificationAuditService.Application.Common.Interfaces.Ports;

public interface IStaffSupportScopeResolver
{
    Task<StaffSupportScope> ResolveCurrentStaffScopeAsync(CancellationToken ct = default);
}
