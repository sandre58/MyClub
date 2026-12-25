// -----------------------------------------------------------------------
// <copyright file="MediaPurgeHostedServiceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MyClub.PlayUp.Host.Hosting;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

public sealed class MediaPurgeHostedServiceTests
{
    [Fact]
    public async Task Failed_purge_is_retried_at_the_next_intervalAsync()
    {
        var scopes = new FailingScopeFactory(expectedAttempts: 3);
        using var service = new MediaPurgeHostedService(
            scopes,
            new MediaPurgeOptions { Interval = TimeSpan.FromMilliseconds(10) },
            NullLogger<MediaPurgeHostedService>.Instance);

        await service.StartAsync(CancellationToken.None);
        await scopes.ExpectedAttemptsReached.WaitAsync(TimeSpan.FromSeconds(30));

        service.ExecuteTask!.IsFaulted.Should().BeFalse();
        await service.StopAsync(CancellationToken.None);
    }

    /// <summary>
    /// Counts purge attempts and fails each of them.
    /// </summary>
    private sealed class FailingScopeFactory(int expectedAttempts) : IServiceScopeFactory
    {
        private readonly TaskCompletionSource _reached = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _attempts;

        public Task ExpectedAttemptsReached => _reached.Task;

        public IServiceScope CreateScope()
        {
            if (Interlocked.Increment(ref _attempts) >= expectedAttempts)
            {
                _reached.TrySetResult();
            }

            throw new InvalidOperationException("The database is unavailable.");
        }
    }
}
