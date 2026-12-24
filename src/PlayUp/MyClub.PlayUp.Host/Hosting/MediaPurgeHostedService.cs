// -----------------------------------------------------------------------
// <copyright file="MediaPurgeHostedService.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using MyClub.Media.Application;
using MyClub.Media.Domain;
using MyClub.PlayUp.Infrastructure.Persistence;

namespace MyClub.PlayUp.Host.Hosting;

/// <summary>
/// Background purge of unreferenced media, at startup and then at every configured interval.
/// </summary>
internal sealed partial class MediaPurgeHostedService(
    IServiceScopeFactory scopeFactory,
    MediaPurgeOptions options,
    ILogger<MediaPurgeHostedService> logger) : BackgroundService
{
    [LoggerMessage(Level = LogLevel.Error, Message = "Media purge failed")]
    private static partial void LogPurgeFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Media purge could not delete file {StorageKey}")]
    private static partial void LogFileNotDeleted(ILogger logger, Exception exception, string storageKey);

    [LoggerMessage(Level = LogLevel.Information, Message = "Media purge deleted media {MediaId}")]
    private static partial void LogMediaDeleted(ILogger logger, Guid mediaId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Media purge deleted file without metadata {StorageKey}")]
    private static partial void LogOrphanFileDeleted(ILogger logger, string storageKey);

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

    internal async Task PurgeOnceAsync(CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();

        // A failure here ends the pass: an incomplete list would delete media that are still used.
        var referenced = await scope.ServiceProvider.GetRequiredService<LogoMediaReferences>()
            .ListAsync(cancellationToken)
            .ConfigureAwait(false);
        var result = await scope.ServiceProvider.GetRequiredService<MediaRetentionService>()
            .PurgeAsync([.. referenced.Select(id => new MediaId(id))], options.Delay, cancellationToken)
            .ConfigureAwait(false);

        foreach (var mediaId in result.DeletedMedia)
        {
            LogMediaDeleted(logger, mediaId);
        }

        foreach (var storageKey in result.DeletedOrphanFiles)
        {
            LogOrphanFileDeleted(logger, storageKey);
        }

        foreach (var failure in result.Failures)
        {
            LogFileNotDeleted(logger, failure.Exception, failure.StorageKey);
        }
    }
}
