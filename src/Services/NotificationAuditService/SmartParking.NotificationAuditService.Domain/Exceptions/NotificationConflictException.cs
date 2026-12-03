namespace SmartParking.NotificationAuditService.Domain.Exceptions;

public class NotificationConflictException : Exception
{
    public string Code { get; }

    public NotificationConflictException(string code, string message) : base(message)
    {
        Code = code;
    }

    public NotificationConflictException(string message) : base(message)
    {
        Code = "RESOURCE_CONFLICT";
    }
}
