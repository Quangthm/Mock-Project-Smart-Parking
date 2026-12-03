using SmartParking.UserService.Domain.Entities;
using UserService.Application.Common.Interfaces.Services;
using UserService.Application.Services;

namespace SmartParking.UserService.Tests;

// Test adapter only. Production DI always resolves PostgresAuthSessionStore.
internal sealed class MemorySessions(TestClock clock) : IAuthSessionStore
{
    private readonly Dictionary<Guid, AuthSession> items = [];
    private readonly object gate = new();
    public bool FailRevoke { get; set; }
    public IReadOnlyList<AuthSession> Snapshot { get { lock (gate) return items.Values.Select(Clone).ToArray(); } }
    public Task AddAsync(AuthSession session, CancellationToken cancellationToken)
    {
        lock (gate) items.Add(session.Id, Clone(session));
        return Task.CompletedTask;
    }
    public Task<bool> IsActiveAsync(Guid id, Guid user, CancellationToken cancellationToken)
    {
        lock (gate) return Task.FromResult(items.Values.Any(s => s.AccessTokenId == id && s.UserId == user
            && s.AccountId != null && !s.IsRevoked && s.AccessExpiresAt > clock.Now && s.ExpiresAt > clock.Now));
    }
    public Task<bool> IsActiveAsync(Guid id, Guid user, Guid account, CancellationToken cancellationToken)
    {
        lock (gate) return Task.FromResult(items.Values.Any(s => s.AccessTokenId == id && s.UserId == user
            && s.AccountId == account && !s.IsRevoked && s.AccessExpiresAt > clock.Now && s.ExpiresAt > clock.Now));
    }
    public Task<AuthSession?> FindByRefreshHashAsync(string hash, CancellationToken cancellationToken)
    {
        lock (gate) return Task.FromResult(items.Values.FirstOrDefault(s => s.TokenHash == hash) is { } s ? Clone(s) : null);
    }
    public Task<bool> RotateAsync(AuthSession old, Guid id, string hash, DateTimeOffset expires, CancellationToken cancellationToken)
    {
        lock (gate)
        {
            if (!items.TryGetValue(old.Id, out var s) || !SessionLifetime.CanRefresh(s, clock.Now)
                || s.TokenHash != old.TokenHash || s.AccessTokenId != old.AccessTokenId || s.UserId != old.UserId)
                return Task.FromResult(false);
            if (s.AccountId is null || s.AccountId != old.AccountId) return Task.FromResult(false);
            s.AccessTokenId = id; s.TokenHash = hash; s.AccessExpiresAt = expires; s.LastRefreshedAt = clock.Now;
            return Task.FromResult(true);
        }
    }
    public Task<bool> RevokeAsync(Guid id, Guid user, string hash, CancellationToken cancellationToken)
    {
        if (FailRevoke) throw new InvalidOperationException("Simulated database outage");
        lock (gate)
        {
            var s = items.Values.FirstOrDefault(s => s.AccessTokenId == id && s.UserId == user && s.TokenHash == hash
                && !s.IsRevoked && s.AccessExpiresAt > clock.Now && s.ExpiresAt > clock.Now);
            if (s is null) return Task.FromResult(false);
            s.IsRevoked = true;
            return Task.FromResult(true);
        }
    }
    private static AuthSession Clone(AuthSession s) => new()
    {
        Id = s.Id, UserId = s.UserId, AccountId = s.AccountId, AccessTokenId = s.AccessTokenId, TokenHash = s.TokenHash,
        AccessExpiresAt = s.AccessExpiresAt, ExpiresAt = s.ExpiresAt, CreatedAt = s.CreatedAt, IsRevoked = s.IsRevoked,
        LastRefreshedAt = s.LastRefreshedAt
    };
}