namespace SmartParking.NotificationAuditService.Application.Common.Interfaces.Services;

public interface ICurrentUserService
{
    Guid? UserId { get; }
    Guid? AccountId => null;
    string? UserRole { get; }
    bool IsAuthenticated { get; }
    bool IsAdmin => string.Equals(UserRole, "Admin", StringComparison.OrdinalIgnoreCase);
}
