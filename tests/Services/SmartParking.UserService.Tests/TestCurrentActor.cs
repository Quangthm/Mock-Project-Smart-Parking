using UserService.Application.Common.Interfaces.Services;

namespace SmartParking.UserService.Tests;

internal sealed class TestCurrentActor(Guid? userId, string? role = null, Guid? accountId = null, Guid? accessTokenId = null) : ICurrentActor
{
    public Guid? UserId { get; } = userId;
    public string? Role { get; } = role;
    public Guid? AccountId { get; } = accountId;
    public Guid? AccessTokenId { get; } = accessTokenId;
}