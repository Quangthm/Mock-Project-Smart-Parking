using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace SmartParking.OperationService.Tests;

internal sealed class DiscoveryBatchCommandObserver(Func<DbCommand, CancellationToken, Task> duringSessions)
    : DbCommandInterceptor
{
    internal int Selects { get; private set; }

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command,
        CommandEventData eventData, InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
    {
        Selects++;
        if (command.CommandText.Contains("FROM parking_sessions f", StringComparison.Ordinal))
            await duringSessions(command, cancellationToken);
        return result;
    }
}
