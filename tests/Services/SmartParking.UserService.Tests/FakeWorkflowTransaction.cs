using UserService.Application.Common.Interfaces.Persistence;

namespace SmartParking.UserService.Tests;

internal sealed class FakeWorkflowTransaction : IUnitOfWorkTransaction
{
    public bool Committed { get; private set; }

    public Task CommitAsync(CancellationToken cancellationToken)
    {
        Committed = true;
        return Task.CompletedTask;
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}