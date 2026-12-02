using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using SmartParking.OperationService.Application.Passes;

namespace SmartParking.OperationService.Infrastructure.Reservations;

public sealed class PassSubscriptionAuthorizationWorker(
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<PassSubscriptionAuthorizationWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(1), clock);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                var requests = scope.ServiceProvider.GetRequiredService<IPassSubscriptionRequestRepository>();
                var due = await requests.DueAsync(clock.GetUtcNow(), stoppingToken);
                foreach (var id in due)
                {
                    try
                    {
                        using var workScope = scopes.CreateScope();
                        await workScope.ServiceProvider.GetRequiredService<IMediator>()
                            .Send(new AdvancePassSubscriptionAuthorizationCommand(id), stoppingToken);
                    }
                    catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { throw; }
                    catch (Exception error)
                    {
                        logger.LogWarning("Pass-subscription authorization retry retained ({FailureType}).", error.GetType().Name);
                    }
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception error)
            {
                logger.LogWarning("Pass-subscription authorization sweep failed ({FailureType}).", error.GetType().Name);
            }
        }
    }
}
