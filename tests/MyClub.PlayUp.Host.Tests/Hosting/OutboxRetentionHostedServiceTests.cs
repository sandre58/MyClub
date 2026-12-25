// -----------------------------------------------------------------------
// <copyright file="OutboxRetentionHostedServiceTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using MyClub.PlayUp.Host.Hosting;
using MyClub.PlayUp.Infrastructure.Persistence.Outbox;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

public sealed class OutboxRetentionHostedServiceTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(30);

    [Fact]
    public async Task First_purge_does_not_wait_for_the_intervalAsync()
    {
        var purges = new FailingPurgeScopeFactory(expectedAttempts: 1);
        using var service = CreateService(purges, TimeSpan.FromHours(24));

        await service.StartAsync(CancellationToken.None);
        await purges.ExpectedAttemptsReached.WaitAsync(Timeout);

        await service.StopAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Failed_purge_is_retried_at_the_next_intervalAsync()
    {
        var purges = new FailingPurgeScopeFactory(expectedAttempts: 3);
        using var service = CreateService(purges, TimeSpan.FromMilliseconds(10));

        await service.StartAsync(CancellationToken.None);
        await purges.ExpectedAttemptsReached.WaitAsync(Timeout);

        service.ExecuteTask!.IsFaulted.Should().BeFalse();
        await service.StopAsync(CancellationToken.None);
    }

    private static OutboxRetentionHostedService CreateService(IServiceScopeFactory scopeFactory, TimeSpan interval) =>
        new(
            scopeFactory,
            new PlayUpOutboxRetentionOptions { Interval = interval },
            new FakeClock(new DateTimeOffset(2026, 12, 23, 0, 0, 0, TimeSpan.Zero)),
            NullLogger<OutboxRetentionHostedService>.Instance);

    /// <summary>
    /// Counts purge attempts and fails each of them.
    /// </summary>
    private sealed class FailingPurgeScopeFactory(int expectedAttempts) : IServiceScopeFactory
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

            throw new InvalidOperationException("Simulated purge failure.");
        }
    }
}
