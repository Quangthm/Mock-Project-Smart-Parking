using System.Collections.Concurrent;

namespace UserService.API.Hubs;

public sealed class AccessConnections
{
    public ConcurrentDictionary<string, AccessConnection> Items { get; } = new();
}