using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Payments.Contracts;
using Payments.Contracts.Interfaces;

namespace Payments.Infrastructure.Workers;

// Temporary: Hangfire (Scheduler module, week 3) will replace this loop.
internal sealed class TransferRecoveryWorker(IServiceScopeFactory scopes, ILogger<TransferRecoveryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var payments = scope.ServiceProvider.GetRequiredService<IPaymentsService>();
                var recovered = await payments.RecoverStuckTransfersAsync(TimeSpan.FromMinutes(1), stoppingToken);
                if (recovered > 0)
                    logger.LogInformation("Recovery looked at {Count} stuck transfers", recovered);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex) { logger.LogError(ex, "Transfer recovery cycle failed"); }

            try { await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }
}