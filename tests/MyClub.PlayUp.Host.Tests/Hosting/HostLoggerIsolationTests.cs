// -----------------------------------------------------------------------
// <copyright file="HostLoggerIsolationTests.cs" company="Stéphane ANDRE">
// Copyright (c) Stéphane ANDRE. All rights reserved.
// </copyright>
// -----------------------------------------------------------------------

using System.Collections.Concurrent;
using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Serilog.Core;
using Serilog.Events;
using Xunit;

namespace MyClub.PlayUp.Host.Tests;

/// <summary>
/// Hosts that run in the same process, as in parallel test collections, must not write to each other's logger.
/// </summary>
[Collection("host-postgres-1")]
[Trait("Category", "Integration")]
public sealed partial class HostLoggerIsolationTests(HostPostgresFixture fixture)
{
    [IntegrationFact]
    public async Task A_second_Host_does_not_receive_the_logs_of_the_firstAsync()
    {
        var firstSink = new CapturingSink();
        var secondSink = new CapturingSink();
        await using var first = CreateFactory(firstSink);
        using var firstClient = first.CreateClient();
        await using var second = CreateFactory(secondSink);
        using var secondClient = second.CreateClient();
        var path = $"/isolation-{Guid.NewGuid():N}";
        var entry = Guid.NewGuid();

        using var response = await firstClient.GetAsync(new Uri(path, UriKind.Relative));
        LogEntry(first.Services.GetRequiredService<ILogger<HostLoggerIsolationTests>>(), entry);

        firstSink.Entries.Should().Contain(entry);
        firstSink.RequestPaths.Should().Contain(path);
        secondSink.Entries.Should().NotContain(entry);
        secondSink.RequestPaths.Should().NotContain(path);
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Isolation entry {EntryId}")]
    private static partial void LogEntry(ILogger logger, Guid entryId);

    private PlayUpWebApplicationFactory CreateFactory(CapturingSink sink) =>
        new(fixture.ConnectionString, configureServices: services => services.AddSingleton<ILogEventSink>(sink));

    private sealed class CapturingSink : ILogEventSink
    {
        private readonly ConcurrentQueue<LogEvent> _events = new();

        public IEnumerable<object?> Entries => Values("EntryId");

        // Only the request log entries have a duration.
        public IEnumerable<object?> RequestPaths => _events
            .Where(static logEvent => logEvent.Properties.ContainsKey("Elapsed"))
            .Select(static logEvent => Value(logEvent, "RequestPath"));

        public void Emit(LogEvent logEvent) => _events.Enqueue(logEvent);

        private static object? Value(LogEvent logEvent, string property) =>
            (logEvent.Properties.GetValueOrDefault(property) as ScalarValue)?.Value;

        private IEnumerable<object?> Values(string property) =>
            _events.Select(logEvent => Value(logEvent, property));
    }
}
