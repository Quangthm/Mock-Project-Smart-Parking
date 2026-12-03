namespace SmartParking.NotificationAuditService.Application.Common.Exceptions;

public sealed class NotificationDependencyUnavailableException(string code, string message) : Exception(message)
{
    public string Code { get; } = code;
}
