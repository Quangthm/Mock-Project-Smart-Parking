namespace UserService.Application.DTOs;

public sealed record UserLoginActivity(DateTimeOffset CreatedAt, DateTimeOffset ExpiresAt,
    bool IsRevoked, Guid? AccountId = null);