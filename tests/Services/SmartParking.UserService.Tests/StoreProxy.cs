using System.Reflection;
using System.Text.Json;
using SmartParking.UserService.Domain.Entities;
using SmartParking.UserService.Domain.Enum;
using UserService.Application.Common.Interfaces.Persistence;
using UserService.Application.DTOs;

namespace SmartParking.UserService.Tests;

// Strict application-port fake: unexpected queries fail, and uncommitted writes
// roll back. This tests coordination without pretending to test PostgreSQL locks.
internal class StoreProxy : DispatchProxy
{
    public OwnerApplication Application = new()
    {
        Id = Guid.NewGuid(), UserId = Guid.NewGuid(), BusinessName = "Owner business",
        LotSetupJson = JsonSerializer.Serialize(new OwnerLotSetupDto { Name = "Lot", Address = "Address" })
    };
    public User User;
    public readonly List<WorkflowDelivery> Deliveries = [];
    public bool InTransaction, FailFinalizeCommit, TenantExists, AdminAllowed = true;
    public StoreProxy()
    {
        User = new() { Id = Application.UserId, FullName = "Owner", Email = "owner@example.com", Phone = "0901234567", EmailVerifiedAt = DateTimeOffset.UtcNow, Status = UserStatus.PendingApproval };
        var account = new Account { Id = Guid.NewGuid(), UserId = User.Id.Value, User = User, Status = "PENDING_APPROVAL" };
        account.RoleCode = "BUSINESS_OWNER";
        User.Accounts.Add(account);
    }
    protected override object? Invoke(MethodInfo? method, object?[]? args) => method!.Name switch
    {
        "BeginTransactionAsync" => Begin(),
        "IsActiveAdminAsync" => Task.FromResult(AdminAllowed),
        "LockOwnerApplicationAsync" => Task.FromResult<OwnerApplication?>(Application),
        "LockUserAsync" => Task.FromResult(User),
        "LockOwnerAccountsAsync" => Task.CompletedTask,
        "HasPendingOwnerAccountAsync" => Task.FromResult(true),
        "EnsureOwnerTenantAsync" => EnsureTenant(args!),
        "SaveChangesAsync" => Task.FromResult(1),
        "ReadOwnerDecisionDeliveriesAsync" => Task.FromResult(Deliveries.ToArray()),
        "ResetTracking" => null,
        "Stage" => Stage(args![0]!),
        _ => throw new NotSupportedException(method.Name)
    };
    private object? Stage(object value) { Deliveries.Add(Assert.IsType<WorkflowDelivery>(value)); return null; }
    private Task EnsureTenant(object?[] args)
    {
        Assert.True(InTransaction);
        Assert.Equal(Application.Id, (Guid)args[0]!);
        Assert.Equal("pending", Application.Status);
        TenantExists = true;
        return Task.CompletedTask;
    }
    private Task<IUnitOfWorkTransaction> Begin()
    {
        Assert.False(InTransaction);
        InTransaction = true;
        return Task.FromResult<IUnitOfWorkTransaction>(new Transaction(this));
    }
    private sealed class Transaction(StoreProxy owner) : IUnitOfWorkTransaction
    {
        private readonly string status = owner.Application.Status;
        private readonly Guid? intent = owner.Application.ApprovalRequestedBy;
        private readonly UserStatus userStatus = owner.User.Status;
        private readonly string accountStatus = owner.User.Accounts.Single().Status;
        private readonly int deliveryCount = owner.Deliveries.Count;
        private readonly bool tenantExists = owner.TenantExists;
        private bool committed;
        public Task CommitAsync(CancellationToken ct)
        {
            if (owner.FailFinalizeCommit && owner.Application.Status == "approved") throw new IOException("commit failed");
            committed = true;
            return Task.CompletedTask;
        }
        public ValueTask DisposeAsync()
        {
            if (!committed)
            {
                owner.Application.Status = status;
                owner.Application.ApprovalRequestedBy = intent;
                owner.User.Status = userStatus;
                owner.User.Accounts.Single().Status = accountStatus;
                owner.TenantExists = tenantExists;
                owner.Deliveries.RemoveRange(deliveryCount, owner.Deliveries.Count - deliveryCount);
            }
            owner.InTransaction = false;
            return ValueTask.CompletedTask;
        }
    }
}