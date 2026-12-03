namespace UserService.API.Hubs;

public sealed record AccessConnection(Guid Actor, Guid TokenId, Action Abort);