using Microsoft.Extensions.DependencyInjection;
using UserService.Application.Common.Interfaces.Services;

namespace SmartParking.UserService.Tests;

internal sealed class FailFastOperationsParkingHistoryClient : IOperationsParkingHistoryClient
{
    public static void Register(IServiceCollection services) =>
        services.AddSingleton<IOperationsParkingHistoryClient, FailFastOperationsParkingHistoryClient>();

    public Task<IReadOnlyList<OperationsParkingSession>> ReadAsync(
        OperationsParkingHistoryRequest request,
        CancellationToken ct) =>
        Task.FromException<IReadOnlyList<OperationsParkingSession>>(
            new InvalidOperationException("An unrelated test unexpectedly requested parking history."));
}
