using SmartParking.UserService.Domain.Entities;
using SmartParking.UserService.Domain.Enum;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.Common.Models.JwT;
using UserService.Application.Services;
using UserService.Application.Usecase.Login;
using UserService.Infrastructure.Services;

namespace SmartParking.UserService.Tests;

internal sealed class AuthTestFixture : IUserRepository, IUnitOfWork, ICurrentAccessStore
{
    private static readonly string PasswordHash = new BcryptPasswordService().Hash("Password@123");
    public TestClock Clock { get; } = new();
    public MemorySessions Sessions { get; }
    public User User { get; } = new()
    {
        Id = Guid.Parse("11111111-1111-1111-1111-111111111111"), Email = "driver@gmail.com", FullName = "Demo Driver",
        PasswordHash = PasswordHash, Status = UserStatus.Active, EmailVerifiedAt = DateTimeOffset.UnixEpoch,
        Accounts = [new Account { RoleCode = "DRIVER" }]
    };
    public AuthenticationPolicy Policy { get; } = new();
    public JwtOptions Options { get; } = new() { Issuer = "test-issuer", Audience = "test-audience" };
    public JwtKeyProvider Keys { get; }
    public AccessTokenService Tokens { get; }
    public AuthSessionService Auth { get; }
    public LoginCommandHandler Login { get; }
    public int Saved { get; private set; }
    public bool FailSave { get; set; }
    public IUserRepository UserRepository => this;
    public AuthTestFixture()
    {
        foreach (var account in User.Accounts)
        {
            account.Id = Guid.Parse("22222222-2222-2222-2222-222222222222");
            account.UserId = User.Id!.Value;
            account.User = User;
        }
        Sessions = new(Clock);
        Keys = new(Options, true);
        Tokens = new(Options, Keys, Sessions, Clock);
        Auth = new(Tokens, Sessions, Policy, Clock);
        Login = new(this, new BcryptPasswordService(), Auth, Policy, Clock);
    }
    public Task<CurrentAccessState?> LoadCurrentAsync(Guid accountId, Guid accessTokenId, CancellationToken cancellationToken)
    {
        var account = User.Accounts.SingleOrDefault(a => a.Id == accountId);
        var session = Sessions.Snapshot.SingleOrDefault(s => s.AccessTokenId == accessTokenId);
        return Task.FromResult(account is null || session is null ? null
            : new CurrentAccessState(User, account, session, account.RoleCode));
    }
    public Task<CurrentAccessState?> LockCurrentAsync(Guid accountId, Guid accessTokenId, CancellationToken cancellationToken) =>
        LoadCurrentAsync(accountId, accessTokenId, cancellationToken);
    public Task<LoginResult> SignIn(string password = "Password@123", string email = "driver@gmail.com") =>
        Login.Handle(new LoginCommand { Email = email, Password = password }, default);
    public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken) => Task.FromResult(email == User.Email ? User : null);
    public Task<User?> GetByEmailForLoginAsync(string email, CancellationToken cancellationToken) => GetByEmailAsync(email, cancellationToken);
    public Task<User?> GetByIdWithRolesAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(id == User.Id ? User : null);
    public Task<User?> GetByIdForUpdateAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(id == User.Id ? User : null);
    public Task<User?> LockUserAndAccountsForRefreshAsync(Guid id, CancellationToken cancellationToken) => Task.FromResult(id == User.Id ? User : null);
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        if (FailSave) throw new InvalidOperationException("Simulated database outage");
        Saved++; return Task.FromResult(1);
    }
    public Task<IUnitOfWorkTransaction> BeginTransactionAsync(CancellationToken cancellationToken) => Task.FromResult<IUnitOfWorkTransaction>(new Transaction());
    private sealed class Transaction : IUnitOfWorkTransaction
    {
        public Task CommitAsync(CancellationToken cancellationToken) => Task.CompletedTask;
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
    public Task AddAsync(User entity, CancellationToken cancellationToken) => Task.CompletedTask;
    public Task AddRangeAsync(List<User> entities, CancellationToken cancellationToken) => Task.CompletedTask;
    public IQueryable<User> Query() => new[] { User }.AsQueryable();
    public IQueryable<User> QueryIncludingDeleted() => Query();
    public void Remove(User entity) { }
    public void Update(User entity) { }
}