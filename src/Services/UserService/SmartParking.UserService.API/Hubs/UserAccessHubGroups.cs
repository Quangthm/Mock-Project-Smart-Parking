namespace UserService.API.Hubs;

/// <summary>Stable SignalR group names used for scoped access revocation.</summary>
public static class UserAccessHubGroups
{
    public static string ForUser(Guid userId) => $"user:{userId:N}";

    public static string ForAccount(Guid accountId) => $"account:{accountId:N}";
}