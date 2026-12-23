using Meadow.Api.Infrastructure;
using Meadow.Data.Services;
using Meadow.Data.Sql;
using Microsoft.EntityFrameworkCore;

namespace Meadow.Api.BackgroundServices;

/// <summary>
/// Der Takt des Kuh-Abgleichs: einmal beim Start, danach im Abstand aus CowSyncOptions.
/// Der Lauf selbst - auch das Protokollieren und das Bump fuer offene Clients - gehoert
/// CowSyncRunner, damit Takt und Knopfdruck sich nie in die Quere kommen.
/// </summary>
public class CowSyncBackgroundService(
    CowSyncRunner runner, CowSyncOptions options, IDbContextFactory<DatabaseContext> contextFactory) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Interval);
        do
        {
            await SyncAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task SyncAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var context = await contextFactory.CreateDbContextAsync(cancellationToken);
            if (!await context.Database.CanConnectAsync(cancellationToken))
            {
                LoggerService.LogWarning(typeof(CowSyncBackgroundService), "Database connection unavailable. Skipping cow sync.");
                return;
            }

            await runner.RunIfIdleAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // Graceful shutdown, nothing to log.
        }
        catch (Exception e)
        {
            LoggerService.LogError(typeof(CowSyncBackgroundService), "Error during cow sync: {@Message}", e, e.Message);
        }
    }
}
