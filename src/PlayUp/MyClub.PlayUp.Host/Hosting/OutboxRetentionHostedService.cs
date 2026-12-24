// -----------------------------------------------------------------------
// <copyright file="OutboxRetentionHostedService.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.PlayUp.Domain.Common;
using MyClub.PlayUp.Infrastructure.Persistence.Outbox;

namespace MyClub.PlayUp.Host.Hosting;

/// <summary>
/// Background purge of expired transactional outbox rows, at startup and then at every configured interval.
/// </summary>
internal sealed partial class OutboxRetentionHostedService(
    IServiceScopeFactory scopeFactory,
    PlayUpOutboxRetentionOptions options,
    IClock clock,
    ILogger<OutboxRetentionHostedService> logger) : BackgroundService
{
    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox retention purge failed")]
    private static partial void LogPurgeFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Outbox retention purge deleted {DeletedCount} rows")]
    private static partial void LogPurged(ILogger logger, int deletedCount);

    /// <inheritdoc />
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Interval);
        do
        {
            try
            {
                await PurgeOnceAsync(stoppingToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception exception)
            {
                LogPurgeFailed(logger, exception);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken).ConfigureAwait(false));
    }

    private async Task PurgeOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var purge = scope.ServiceProvider.GetRequiredService<OutboxRetentionPurge>();
        var deleted = await purge.PurgeExpiredAsync(clock.UtcNow, cancellationToken).ConfigureAwait(false);
        if (deleted > 0)
        {
            LogPurged(logger, deleted);
        }
    }
}
